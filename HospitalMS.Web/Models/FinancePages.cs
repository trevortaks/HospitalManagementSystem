using System.Globalization;
using HospitalMS.Business.Models;

namespace HospitalMS.Web.Models;

public sealed record RefundForm(RequestRefundRequest Entry, InvoiceResponse Invoice, PaymentResponse Payment, decimal Left, string? Error = null);

/// <param name="Amounts">What was typed, by line, when the form comes back with a message.</param>
public sealed record CreditNoteForm(Guid Id, CreditableInvoice Invoice, string? Cause, string? Reason, IReadOnlyDictionary<Guid, string?> Amounts, string? Error = null);

public sealed record RefundPage(RefundResponse Refund, IReadOnlyList<string> Methods);

/// <param name="Shift">Null when the person has no open shift.</param>
/// <param name="Currencies">The other currencies whose cash is counted: those with a rate, and those in the drawer.</param>
public sealed record CashierPage(
    ShiftReport? Shift, IReadOnlyList<string> Currencies, string? Counted = null, string? Explanation = null, string? Error = null, Dictionary<string, decimal>? Other = null);

public sealed record ExchangeRatesPage(ExchangeRates Rates, string? Currency = null, string? Rate = null, string? Error = null);

public sealed record FinanceReportPage(
    string Name, DateOnly From, DateOnly To, object? Data, IReadOnlyList<LedgerDifference> Differences, string? Error = null)
{
    public static readonly IReadOnlyList<(string Name, string Title)> All =
    [
        ("collections", "Daily collections"), ("revenue", "Revenue"), ("balances", "Outstanding balances"),
        ("corrections", "Refunds and credit notes"), ("shifts", "Cashier shifts")
    ];

    public string Title => All.First(r => r.Name == Name).Title;
}

/// <summary>The rules for money as a form sends them.</summary>
public sealed class FinanceRulesForm
{
    public decimal? ManagerApprovalLimit { get; set; }
    public bool AllowOwnApproval { get; set; }
    public bool RefundOwnCash { get; set; }
    public bool CashNeedsShift { get; set; }
    public string? DebtDays { get; set; }
    public bool DebtFromDueDate { get; set; }
    public string? PaymentMethods { get; set; }

    public static FinanceRulesForm From(FinancePolicy p) => new()
    {
        ManagerApprovalLimit = p.ManagerApprovalLimit, AllowOwnApproval = p.AllowOwnApproval, RefundOwnCash = p.RefundOwnCash, CashNeedsShift = p.CashNeedsShift,
        DebtDays = string.Join(", ", p.DebtDays), DebtFromDueDate = p.DebtFromDueDate, PaymentMethods = string.Join('\n', p.PaymentMethods)
    };

    /// <summary>Days that are not a number become 0, which the API refuses with a message.</summary>
    public FinancePolicy ToPolicy() => new(
        ManagerApprovalLimit, AllowOwnApproval, RefundOwnCash, CashNeedsShift,
        [.. (DebtDays ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(d => int.TryParse(d, NumberStyles.None, CultureInfo.InvariantCulture, out var days) ? days : 0)],
        DebtFromDueDate,
        [.. (PaymentMethods ?? "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)]);
}

public sealed record FinanceRulesPage(FinanceRulesForm Form, string Previous, string? Error = null);
