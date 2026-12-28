using System.Globalization;
using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>What everything that changes money has in common.</summary>
internal static class FinanceRules
{
    // ── Settings ─────────────────────────────────────────────────────────────

    /// <summary>A value that is missing or cannot be right counts as not set.</summary>
    public static async Task<FinancePolicy> GetFinancePolicyAsync(this HospitalDbContext dbContext, CancellationToken cancellationToken)
    {
        var values = await dbContext.HospitalSettings.AsNoTracking().Where(s => s.Key.StartsWith("Finance."))
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
        var policy = FinancePolicy.Default;
        if (decimal.TryParse(values.GetValueOrDefault(HospitalSetting.ManagerApprovalLimit), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var limit))
            policy = policy with { ManagerApprovalLimit = limit };
        if (ReadDays(values.GetValueOrDefault(HospitalSetting.DebtDays)) is { } days) policy = policy with { DebtDays = days };
        if (values.GetValueOrDefault(HospitalSetting.PaymentMethods) is { Length: > 0 } methods) policy = policy with { PaymentMethods = methods.Split('\n') };
        return policy with
        {
            AllowOwnApproval = values.GetValueOrDefault(HospitalSetting.AllowOwnApproval) == "true",
            RefundOwnCash = values.GetValueOrDefault(HospitalSetting.RefundOwnCash) == "true",
            CashNeedsShift = values.GetValueOrDefault(HospitalSetting.CashNeedsShift) == "true",
            DebtFromDueDate = values.GetValueOrDefault(HospitalSetting.DebtFromDueDate) == "true"
        };
    }

    public static IReadOnlyDictionary<string, string?> ToSettings(FinancePolicy p) => new Dictionary<string, string?>
    {
        [HospitalSetting.ManagerApprovalLimit] = p.ManagerApprovalLimit?.ToString("0.00", CultureInfo.InvariantCulture),
        [HospitalSetting.AllowOwnApproval] = p.AllowOwnApproval ? "true" : null,
        [HospitalSetting.RefundOwnCash] = p.RefundOwnCash ? "true" : null,
        [HospitalSetting.CashNeedsShift] = p.CashNeedsShift ? "true" : null,
        [HospitalSetting.DebtFromDueDate] = p.DebtFromDueDate ? "true" : null,
        [HospitalSetting.DebtDays] = string.Join(',', p.DebtDays),
        [HospitalSetting.PaymentMethods] = string.Join('\n', p.PaymentMethods)
    };

    private static int[]? ReadDays(string? text)
    {
        var parts = (text ?? "").Split(',').Select(t => int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var d) ? d : 0).ToArray();
        return AreDays(parts) ? parts : null;
    }

    public static bool AreDays(IReadOnlyList<int> days) =>
        days.Count is >= 1 and <= 6 && days[0] > 0 && days[^1] <= 3650 && days.Zip(days.Skip(1)).All(p => p.First < p.Second);

    // ── Input ────────────────────────────────────────────────────────────────

    /// <summary>The database keeps two decimals and would round the rest away unseen.</summary>
    public static decimal Cents(decimal amount, string name, bool zeroAllowed = false)
    {
        if (amount < 0 || (amount == 0 && !zeroAllowed)) throw new ArgumentException($"The {name} must be {(zeroAllowed ? "zero or more" : "more than zero")}.");
        if (amount != Math.Round(amount, 2)) throw new ArgumentException($"The {name} can have at most two decimals.");
        if (amount >= 1_000_000_000_000m) throw new ArgumentException($"The {name} is too large.");
        return amount;
    }

    public static string? Text(string? text, int max = 500)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        return text.Length <= max ? text : throw new ArgumentException($"Use at most {max} characters.");
    }

    /// <summary>The moments at which the days of a report begin and end.</summary>
    public static (DateTime From, DateTime To) Range(HospitalClock clock, PeriodQuery period)
    {
        if (period.From == default || period.To == default) throw new ArgumentException("Enter the first and the last day.");
        if (period.To < period.From) throw new ArgumentException("The last day is before the first.");
        if (period.To.DayNumber - period.From.DayNumber > 365) throw new ArgumentException("Choose at most a year.");
        return (clock.Day(period.From).FromUtc, clock.Day(period.To).ToUtc);
    }

    public static string NewNumber(string prefix, HospitalClock clock) =>
        $"{prefix}-{clock.Now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";

    // ── Approval ─────────────────────────────────────────────────────────────

    /// <summary>Why this person may not approve, or null when they may.</summary>
    public static string? WhyNotApprove(this FinancePolicy policy, ICurrentUser user, decimal amount, Guid requestedBy)
    {
        if (user.Role != UserRoles.Admin && !(user.Role == UserRoles.AccountsManager && policy.ManagerApprovalLimit is not null))
            return "Only an administrator can approve this.";
        if (user.Role != UserRoles.Admin && amount > policy.ManagerApprovalLimit)
            return $"Accounts managers can approve up to {policy.ManagerApprovalLimit:0.00}. An administrator has to approve this.";
        return requestedBy == user.Id && !policy.AllowOwnApproval ? "Someone else has to approve what you asked for." : null;
    }

    public static void CheckApproval(this FinancePolicy policy, ICurrentUser user, decimal amount, Guid requestedBy)
    {
        if (policy.WhyNotApprove(user, amount, requestedBy) is { } why) throw new UnauthorizedAccessException(why);
    }

    // ── Invoices ─────────────────────────────────────────────────────────────

    public static decimal Balance(this Invoice invoice) => invoice.TotalAmount - invoice.CreditedAmount - invoice.PaidAmount;

    /// <summary>Call after changing what was paid or credited.</summary>
    public static void Settle(this Invoice invoice)
    {
        invoice.UpdatedAtUtc = DateTime.UtcNow;
        if (invoice.Status is InvoiceStatus.Draft or InvoiceStatus.Voided) return;
        invoice.Status =
            invoice.TotalAmount > 0 && invoice.CreditedAmount >= invoice.TotalAmount ? InvoiceStatus.Credited
            : invoice.Balance() <= 0 ? InvoiceStatus.Paid
            : invoice.PaidAmount > 0 ? InvoiceStatus.PartiallyPaid
            : InvoiceStatus.Issued;
    }

    /// <summary>
    /// Each line's part of the invoice total. Discount and tax belong to the whole invoice, so they are spread over the lines
    /// in proportion to their prices. The parts always add up to the total, to the cent.
    /// </summary>
    public static Dictionary<Guid, decimal> Shares(IEnumerable<(Guid Id, decimal Price)> lines, decimal total)
    {
        var ordered = lines.OrderBy(l => l.Id).ToList();
        var subtotal = ordered.Sum(l => l.Price);
        var shares = new Dictionary<Guid, decimal>();
        decimal prices = 0, given = 0;
        for (var i = 0; i < ordered.Count; i++)
        {
            prices += ordered[i].Price;
            var until = i == ordered.Count - 1 ? total : subtotal == 0 ? 0 : Math.Round(total * prices / subtotal, 2, MidpointRounding.AwayFromZero);
            shares[ordered[i].Id] = until - given;
            given = until;
        }
        return shares;
    }

    // ── Shifts ───────────────────────────────────────────────────────────────

    /// <summary>
    /// The person's open shift, which then cannot be closed until this transaction ends. Always taken before the invoice, so
    /// that nobody waits for each other.
    /// </summary>
    public static async Task<Guid?> LockOpenShiftAsync(this HospitalDbContext dbContext, Guid userId, CancellationToken cancellationToken)
    {
        await dbContext.LockAsync(ShiftKey(userId), cancellationToken);
        return await dbContext.CashierShifts.Where(s => s.UserId == userId && s.Status == ShiftStatus.Open)
            .Select(s => (Guid?)s.Id).SingleOrDefaultAsync(cancellationToken);
    }

    public static string ShiftKey(Guid userId) => $"shift:{userId}";

    public static void CheckMethod(this FinancePolicy policy, string method, Guid? shiftId)
    {
        if (!policy.PaymentMethods.Contains(method)) throw new ArgumentException("Choose a payment method from the list.");
        if (method == PaymentMethod.Cash && policy.CashNeedsShift && shiftId is null)
            throw new InvalidOperationException("Open your cashier shift first. Cash is only taken and given back in a shift.");
    }
}
