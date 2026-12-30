using HospitalMS.Business.Models;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>What an insurer lists for the services of an invoice. The hospital's own prices are never changed by a tariff.</summary>
internal static class TariffPricing
{
    public static async Task<string?> GetCurrencyAsync(this HospitalDbContext dbContext, CancellationToken cancellationToken) =>
        await dbContext.HospitalProfiles.OrderByDescending(p => p.Id).Select(p => p.Currency).FirstOrDefaultAsync(cancellationToken);

    /// <summary>How much of the schedule's currency is one unit of the hospital's; null when nobody has said.</summary>
    public static decimal? Rate(this TariffSchedule schedule, string? currency) => schedule.Currency == currency ? 1 : schedule.ExchangeRate;

    public static decimal? For(this TariffItem item, string? plan) =>
        plan is not null && item.PlanAmounts.TryGetValue(plan, out var amount) ? amount : item.Amount;

    /// <summary>
    /// The lines of an invoice with their codes and what the policy's insurer lists for them. Discount and tax are spread over the
    /// lines, and what was credited is not claimed.
    /// </summary>
    public static async Task<IReadOnlyList<ClaimLineResponse>> CompareAsync(
        this HospitalDbContext dbContext, Invoice invoice, TariffSchedule? schedule, string? plan, string? currency, CancellationToken cancellationToken)
    {
        var lines = await dbContext.InvoiceLineItems.AsNoTracking().Include(l => l.ChargeItem).Where(l => l.InvoiceId == invoice.Id).ToListAsync(cancellationToken);
        var credited = await dbContext.CreditNoteLines.Where(l => l.CreditNote.InvoiceId == invoice.Id && l.CreditNote.Status == CreditNoteStatus.Approved)
            .GroupBy(l => l.InvoiceLineItemId).Select(g => new { g.Key, Amount = g.Sum(l => l.Amount) }).ToDictionaryAsync(g => g.Key, g => g.Amount, cancellationToken);
        var shares = FinanceRules.Shares(lines.Select(l => (l.Id, l.TotalPrice)), invoice.TotalAmount);

        var codes = lines.Select(l => l.ChargeItem.TariffCode).OfType<string>().Distinct().ToList();
        var items = schedule is null || codes.Count == 0 ? [] : await dbContext.TariffItems.AsNoTracking()
            .Where(i => i.ScheduleId == schedule.Id && codes.Contains(i.Code)).ToListAsync(cancellationToken);
        var listed = items.ToLookup(i => (i.Section, i.Code));
        var rate = schedule?.Rate(currency);
        // Another tariff of the insurer may write the plan differently, or not have it.
        var known = schedule?.Plans.FirstOrDefault(p => string.Equals(p, plan, StringComparison.OrdinalIgnoreCase));
        var otherPlan = plan is not null && known is null && schedule is { Plans.Length: > 0 } ? $"The tariff has no plan \"{plan}\"; this is for {schedule.Plans[0]}" : null;
        plan = known;

        return [.. lines.OrderBy(l => l.ChargeItem.TariffCode ?? "~", StringComparer.Ordinal).ThenBy(l => l.Description, StringComparer.Ordinal).ThenBy(l => l.Id)
            .Select(l => (Line: l, Charged: shares[l.Id] - credited.GetValueOrDefault(l.Id))).Where(l => l.Charged > 0)
            .Select(l =>
            {
                var (amount, note) = Find(l.Line.ChargeItem);
                return new ClaimLineResponse(l.Line.ChargeItem.TariffCode, l.Line.Description, l.Line.Quantity, l.Charged,
                    amount is { } a ? Math.Round(a / rate!.Value * l.Line.Quantity, 2, MidpointRounding.AwayFromZero) : null, note);
            })];

        (decimal? Amount, string? Note) Find(ChargeItem charge)
        {
            if (charge.TariffCode is null) return (null, "The charge item has no tariff code");
            if (schedule is null) return (null, "The insurer has no tariff for the day of treatment");
            var found = listed[(charge.TariffSection!, charge.TariffCode)].ToList();
            if (found.Count == 0) return (null, "The code is not in the tariff");
            // A code with several lines: the one that was chosen, otherwise the careful guess.
            var item = found.Count == 1 ? found[0] : found.FirstOrDefault(i => i.Description == charge.TariffName);
            var guessed = item is null && found.Select(i => i.For(plan)).Distinct().Count() > 1;
            item ??= found.OrderBy(i => i.For(plan) ?? decimal.MaxValue).First();
            if (item.For(plan) is not { } amount) return (null, item.Note is { } note ? $"No amount in the tariff: {note}" : "No amount in the tariff");
            if (rate is null) return (null, "The tariff has no exchange rate");
            return (amount, guessed ? "The code is listed more than once; this is the lowest amount" : otherPlan);
        }
    }
}
