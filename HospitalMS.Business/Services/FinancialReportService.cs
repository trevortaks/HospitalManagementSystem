using HospitalMS.Business.Models;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>
/// Reports that add up to the records they are made of. Collections count payments on the day they were recorded, and
/// refunds and reversals on the day they were approved. Revenue counts invoices on the day of issue and credit notes on the
/// day of approval, whether anything was paid or not. Drafts and voided invoices are in neither revenue nor debts.
/// </summary>
public interface IFinancialReportService
{
    Task<CollectionsReport> GetCollectionsAsync(PeriodQuery period, CancellationToken cancellationToken = default);
    Task<RevenueBreakdown> GetRevenueAsync(PeriodQuery period, CancellationToken cancellationToken = default);
    Task<CorrectionsReport> GetCorrectionsAsync(PeriodQuery period, CancellationToken cancellationToken = default);
    Task<BalancesReport> GetBalancesAsync(CancellationToken cancellationToken = default);
    /// <summary>Invoices whose stored totals differ from their payments, adjustments and credit notes. There should be none.</summary>
    Task<IReadOnlyList<LedgerDifference>> CheckAsync(CancellationToken cancellationToken = default);
}

public sealed class FinancialReportService(HospitalDbContext dbContext, HospitalClock clock) : IFinancialReportService
{
    private const string NoDepartment = "No department";

    public async Task<CollectionsReport> GetCollectionsAsync(PeriodQuery period, CancellationToken cancellationToken = default)
    {
        var (from, to) = FinanceRules.Range(clock, period);
        var entries = (await dbContext.Payments.AsNoTracking().Where(p => p.PaidAtUtc >= from && p.PaidAtUtc < to)
                .Select(p => new { AtUtc = p.PaidAtUtc, p.Method, Kind = "Payment", p.Amount, p.ShiftId, p.Currency, p.CurrencyAmount }).ToListAsync(cancellationToken))
            .Concat(await dbContext.PaymentAdjustments.AsNoTracking().Where(a => a.CreatedAtUtc >= from && a.CreatedAtUtc < to)
                .Select(a => new { AtUtc = a.CreatedAtUtc, a.Payment.Method, a.Kind, a.Amount, a.ShiftId, a.Payment.Currency,
                    CurrencyAmount = a.Amount < 0 ? -a.Refund.CurrencyAmount : a.Refund.CurrencyAmount }).ToListAsync(cancellationToken))
            .Select(e => (Day: clock.LocalDate(e.AtUtc), e.Method, e.Kind, e.Amount, e.ShiftId, e.Currency, e.CurrencyAmount)).ToList();
        var waiting = await dbContext.Refunds
            .Where(r => r.Kind == RefundKind.Refund && r.Status == RefundStatus.Approved && r.DecidedAtUtc >= from && r.DecidedAtUtc < to)
            .SumAsync(r => r.Amount, cancellationToken);
        return new CollectionsReport(period.From, period.To,
            [.. entries.GroupBy(e => e.Day).OrderBy(g => g.Key).Select(g => new DayCollections(g.Key, Totals(g)))], Totals(entries), waiting,
            entries.Where(e => e.Kind == "Payment" && e.Method == PaymentMethod.Cash && e.ShiftId is null).Sum(e => e.Amount),
            [.. entries.Where(e => e.Currency is not null).GroupBy(e => e.Currency!).OrderBy(g => g.Key, StringComparer.Ordinal)
                .SelectMany(g => Totals(g.Select(e => e with { Amount = e.CurrencyAmount ?? 0 })).Select(t => new CurrencyTotals(g.Key, t)))]);

        static IReadOnlyList<MethodTotals> Totals(IEnumerable<(DateOnly Day, string Method, string Kind, decimal Amount, Guid? ShiftId, string? Currency, decimal? CurrencyAmount)> entries) =>
            [.. entries.GroupBy(e => e.Method).OrderBy(g => g.Key).Select(g => new MethodTotals(g.Key,
                g.Where(e => e.Kind == "Payment").Sum(e => e.Amount),
                -g.Where(e => e.Kind is AdjustmentKind.Refund or AdjustmentKind.RefundFailed).Sum(e => e.Amount),
                -g.Where(e => e.Kind == AdjustmentKind.Reversal).Sum(e => e.Amount)))];
    }

    public async Task<RevenueBreakdown> GetRevenueAsync(PeriodQuery period, CancellationToken cancellationToken = default)
    {
        var (from, to) = FinanceRules.Range(clock, period);
        var issued = await dbContext.Invoices.AsNoTracking()
            .Where(i => i.Status != InvoiceStatus.Draft && i.Status != InvoiceStatus.Voided)
            .Where(i => (i.IssuedAtUtc ?? i.CreatedAtUtc) >= from && (i.IssuedAtUtc ?? i.CreatedAtUtc) < to)
            .Select(i => new { i.Id, i.TotalAmount }).ToListAsync(cancellationToken);
        var lines = await dbContext.InvoiceLineItems.AsNoTracking()
            .Where(l => l.Invoice.Status != InvoiceStatus.Draft && l.Invoice.Status != InvoiceStatus.Voided)
            .Where(l => (l.Invoice.IssuedAtUtc ?? l.Invoice.CreatedAtUtc) >= from && (l.Invoice.IssuedAtUtc ?? l.Invoice.CreatedAtUtc) < to)
            .Select(l => new { l.Id, l.InvoiceId, l.TotalPrice, l.ChargeItem.Code, l.ChargeItem.Description }).ToListAsync(cancellationToken);
        var credits = await dbContext.CreditNoteLines.AsNoTracking()
            .Where(l => l.CreditNote.Status == CreditNoteStatus.Approved
                && l.CreditNote.DecidedAtUtc >= from && l.CreditNote.DecidedAtUtc < to)
            .Select(l => new { l.CreditNoteId, l.CreditNote.InvoiceId, l.Amount, l.InvoiceLineItem.ChargeItem.Code, l.InvoiceLineItem.ChargeItem.Description }).ToListAsync(cancellationToken);

        var departments = await GetDepartmentsAsync([.. issued.Select(i => i.Id).Concat(credits.Select(c => c.InvoiceId)).Distinct()], cancellationToken);
        var services = new List<(string Name, decimal Invoiced, decimal Credited)>();
        var byInvoice = lines.ToLookup(l => l.InvoiceId);
        foreach (var invoice in issued)
        {
            var own = byInvoice[invoice.Id].ToList();
            var shares = FinanceRules.Shares(own.Select(l => (l.Id, l.TotalPrice)), invoice.TotalAmount);
            services.AddRange(own.Select(l => ($"{l.Code} {l.Description}", shares[l.Id], 0m)));
            if (own.Count == 0 && invoice.TotalAmount != 0) services.Add(("Invoices without lines", invoice.TotalAmount, 0m));
        }
        services.AddRange(credits.Select(c => ($"{c.Code} {c.Description}", 0m, c.Amount)));

        return new RevenueBreakdown(period.From, period.To,
            Rows(issued.Select(i => (departments[i.Id], i.TotalAmount, 0m)).Concat(credits.Select(c => (departments[c.InvoiceId], 0m, c.Amount)))),
            Rows(services), issued.Count, credits.Select(c => c.CreditNoteId).Distinct().Count());

        static IReadOnlyList<RevenueRow> Rows(IEnumerable<(string Name, decimal Invoiced, decimal Credited)> parts) =>
            [.. parts.GroupBy(p => p.Name).Select(g => new RevenueRow(g.Key, g.Sum(p => p.Invoiced), g.Sum(p => p.Credited))).OrderByDescending(r => r.Net).ThenBy(r => r.Name)];
    }

    public async Task<CorrectionsReport> GetCorrectionsAsync(PeriodQuery period, CancellationToken cancellationToken = default)
    {
        var (from, to) = FinanceRules.Range(clock, period);
        var adjustments = await dbContext.PaymentAdjustments.AsNoTracking().Where(a => a.CreatedAtUtc >= from && a.CreatedAtUtc < to).OrderBy(a => a.Id)
            .Select(a => new
            {
                a.RefundId, a.Refund.Number, a.Kind, a.CreatedAtUtc, a.InvoiceId, a.Invoice.InvoiceNumber, a.Invoice.Patient.FirstName, a.Invoice.Patient.LastName,
                a.Payment.Method, a.Amount, a.Refund.Reason, a.Refund.CloseNote, By = a.CreatedByUser, a.Refund.Status
            }).ToListAsync(cancellationToken);
        var credits = await dbContext.CreditNotes.AsNoTracking()
            .Where(n => n.Status == CreditNoteStatus.Approved && n.DecidedAtUtc >= from && n.DecidedAtUtc < to).OrderBy(n => n.DecidedAtUtc).ThenBy(n => n.Id)
            .Select(n => new
            {
                n.Id, n.Number, n.DecidedAtUtc, n.InvoiceId, n.Invoice.InvoiceNumber, n.Invoice.Patient.FirstName, n.Invoice.Patient.LastName, n.Cause, n.Amount, n.Reason, By = n.DecidedByUser!
            }).ToListAsync(cancellationToken);
        return new CorrectionsReport(period.From, period.To,
            [.. adjustments.Select(a => new AdjustmentRow(a.RefundId, a.Number, a.Kind, a.CreatedAtUtc, a.InvoiceId, a.InvoiceNumber, $"{a.FirstName} {a.LastName}", a.Method, a.Amount,
                a.Kind == AdjustmentKind.RefundFailed ? a.CloseNote ?? "" : a.Reason, PersonName.Of(a.By), a.Status))],
            [.. credits.Select(n => new CreditRow(n.Id, n.Number, n.DecidedAtUtc!.Value, n.InvoiceId, n.InvoiceNumber, $"{n.FirstName} {n.LastName}", n.Cause, n.Amount, n.Reason, PersonName.Of(n.By)))]);
    }

    /// <summary>The department kept at the issue; for older invoices, the one the attending doctor is in today.</summary>
    private async Task<Dictionary<Guid, string>> GetDepartmentsAsync(Guid[] invoices, CancellationToken cancellationToken)
    {
        var names = new Dictionary<Guid, string>();
        foreach (var part in invoices.Chunk(5000))
        {
            var rows = await dbContext.Invoices.AsNoTracking().Where(i => part.Contains(i.Id)).Select(i => new
            {
                i.Id,
                Name = i.Department != null ? i.Department.Name
                    : i.IssuedAtUtc != null ? null
                    : dbContext.EmployeeRecords.Where(e => e.UserId == i.Encounter!.AttendingDoctorId).Select(e => e.Department!.Name).FirstOrDefault()
            }).ToListAsync(cancellationToken);
            foreach (var row in rows) names[row.Id] = row.Name ?? NoDepartment;
        }
        return names;
    }

    public async Task<BalancesReport> GetBalancesAsync(CancellationToken cancellationToken = default)
    {
        var policy = await dbContext.GetFinancePolicyAsync(cancellationToken);
        var today = clock.Today;
        var invoices = await dbContext.Invoices.AsNoTracking()
            .Where(i => i.Status != InvoiceStatus.Draft && i.Status != InvoiceStatus.Voided && i.TotalAmount - i.CreditedAmount - i.PaidAmount != 0)
            .Select(i => new
            {
                i.Id, i.PatientId, i.Patient.FirstName, i.Patient.LastName, i.Patient.MedicalRecordNumber,
                Balance = i.TotalAmount - i.CreditedAmount - i.PaidAmount, IssuedAtUtc = i.IssuedAtUtc ?? i.CreatedAtUtc, i.DueDate
            }).ToListAsync(cancellationToken);
        var claims = (await dbContext.InsuranceClaims.AsNoTracking()
                .Where(c => c.Status == ClaimStatus.Approved || c.Status == ClaimStatus.Pending || c.Status == ClaimStatus.Submitted)
                .Where(c => c.Invoice.TotalAmount - c.Invoice.CreditedAmount - c.Invoice.PaidAmount > 0 && c.Invoice.Status != InvoiceStatus.Voided)
                .Select(c => new { c.InvoiceId, c.Status, c.ApprovedAmount, c.SubmittedAtUtc, c.PatientInsurance.Provider.Name }).ToListAsync(cancellationToken))
            .OrderByDescending(c => c.Status == ClaimStatus.Approved).ThenBy(c => c.SubmittedAtUtc).ToLookup(c => c.InvoiceId);

        var insurers = new List<(string Name, decimal Approved, decimal Undecided)>();
        var debts = invoices.Where(i => i.Balance > 0).Select(i =>
        {
            // Never more than is owed: what insurers approved first, then everything that one of them still decides on.
            decimal left = i.Balance, approved = 0, undecided = 0;
            foreach (var claim in claims[i.Id])
            {
                var part = claim.Status == ClaimStatus.Approved ? Math.Min(left, claim.ApprovedAmount ?? 0) : left;
                if (part <= 0) continue;
                left -= part;
                if (claim.Status == ClaimStatus.Approved) { approved += part; insurers.Add((claim.Name, part, 0)); }
                else { undecided += part; insurers.Add((claim.Name, 0, part)); }
            }
            var since = policy.DebtFromDueDate && i.DueDate is { } due ? DateOnly.FromDateTime(due) : clock.LocalDate(i.IssuedAtUtc);
            return (Invoice: i, Approved: approved, Undecided: undecided, Group: AgeGroup(policy.DebtDays, today.DayNumber - since.DayNumber));
        }).ToList();

        return new BalancesReport(today, policy.DebtFromDueDate, AgeGroups(policy.DebtDays),
            [.. debts.GroupBy(d => d.Invoice.PatientId).Select(g => new DebtRow(
                g.Key, $"{g.First().Invoice.FirstName} {g.First().Invoice.LastName}", g.First().Invoice.MedicalRecordNumber, g.Count(),
                g.Sum(d => d.Invoice.Balance), g.Sum(d => d.Approved), g.Sum(d => d.Undecided),
                [.. Enumerable.Range(0, policy.DebtDays.Count + 1).Select(n => g.Where(d => d.Group == n).Sum(d => d.Invoice.Balance))]))
                .OrderByDescending(r => r.Balance).ThenBy(r => r.PatientName)],
            [.. insurers.GroupBy(i => i.Name).Select(g => new InsurerDebt(g.Key, g.Count(), g.Sum(i => i.Approved), g.Sum(i => i.Undecided))).OrderBy(i => i.Insurer)],
            -invoices.Where(i => i.Balance < 0).Sum(i => i.Balance),
            await dbContext.Invoices.Where(i => i.Status == InvoiceStatus.Voided).SumAsync(i => i.PaidAmount, cancellationToken));
    }

    /// <summary>With 30 and 60: up to 30 days, 31 to 60 days, and older. What is not due yet is in the first group.</summary>
    internal static int AgeGroup(IReadOnlyList<int> ends, int days)
    {
        var group = 0;
        while (group < ends.Count && days > ends[group]) group++;
        return group;
    }

    private static IReadOnlyList<string> AgeGroups(IReadOnlyList<int> ends) =>
        [$"0–{ends[0]} days", .. ends.Zip(ends.Skip(1)).Select(p => $"{p.First + 1}–{p.Second} days"), $"Over {ends[^1]} days"];

    public async Task<IReadOnlyList<LedgerDifference>> CheckAsync(CancellationToken cancellationToken = default) =>
        [.. (await dbContext.Invoices.AsNoTracking().Select(i => new
            {
                i.Id, i.InvoiceNumber, i.PaidAmount, i.CreditedAmount,
                Paid = i.Payments.Sum(p => p.Amount) + i.Adjustments.Sum(a => a.Amount),
                Credited = i.CreditNotes.Where(n => n.Status == CreditNoteStatus.Approved).Sum(n => n.Amount)
            })
            .Where(i => i.PaidAmount != i.Paid || i.CreditedAmount != i.Credited).OrderBy(i => i.InvoiceNumber).Take(100).ToListAsync(cancellationToken))
            .Select(i => new LedgerDifference(i.Id, i.InvoiceNumber, i.PaidAmount, i.Paid, i.CreditedAmount, i.Credited))];
}
