using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>Cash drawers: opened with an amount, closed with a count, and looked at by someone else.</summary>
public interface ICashierService
{
    /// <summary>The signed-in person's open shift, or null.</summary>
    Task<ShiftReport?> GetCurrentAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<ShiftSummary>> SearchAsync(string? status, DateOnly? from, DateOnly? to, int page, CancellationToken cancellationToken = default);
    /// <summary>Every shift opened in the period.</summary>
    Task<ShiftsReport> GetReportAsync(PeriodQuery period, CancellationToken cancellationToken = default);
    Task<ShiftReport?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ShiftReport> OpenAsync(OpenShiftRequest request, CancellationToken cancellationToken = default);
    Task<ShiftReport> CloseAsync(CloseShiftRequest request, CancellationToken cancellationToken = default);
    Task<ShiftReport> ReviewAsync(Guid id, string? note, CancellationToken cancellationToken = default);
}

public sealed class CashierService(HospitalDbContext dbContext, ICurrentUser currentUser, HospitalClock clock) : ICashierService
{
    private const int PageSize = 25;

    public async Task<ShiftReport?> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        var id = await dbContext.CashierShifts.Where(s => s.UserId == currentUser.Id && s.Status == ShiftStatus.Open).Select(s => (Guid?)s.Id).SingleOrDefaultAsync(cancellationToken);
        return id is null ? null : await GetAsync(id.Value, cancellationToken);
    }

    public async Task<PagedResult<ShiftSummary>> SearchAsync(string? status, DateOnly? from, DateOnly? to, int page, CancellationToken cancellationToken = default)
    {
        page = Math.Clamp(page, 1, 100_000);
        var query = dbContext.CashierShifts.AsNoTracking();
        if (!string.IsNullOrEmpty(status)) query = query.Where(s => s.Status == status);
        if (from is { } first) { var start = clock.Day(first).FromUtc; query = query.Where(s => s.OpenedAtUtc >= start); }
        if (to is { } last) { var end = clock.Day(last).ToUtc; query = query.Where(s => s.OpenedAtUtc < end); }
        var total = await query.CountAsync(cancellationToken);
        var shifts = await query.Include(s => s.User).Include(s => s.ReviewedByUser).OrderByDescending(s => s.OpenedAtUtc).ThenBy(s => s.Id)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync(cancellationToken);
        return new(await ToSummariesAsync(shifts, cancellationToken), total, page, PageSize);
    }

    public async Task<ShiftsReport> GetReportAsync(PeriodQuery period, CancellationToken cancellationToken = default)
    {
        var (from, to) = FinanceRules.Range(clock, period);
        var shifts = await dbContext.CashierShifts.AsNoTracking().Include(s => s.User).Include(s => s.ReviewedByUser)
            .Where(s => s.OpenedAtUtc >= from && s.OpenedAtUtc < to).OrderBy(s => s.OpenedAtUtc).ThenBy(s => s.Id).ToListAsync(cancellationToken);
        return new(period.From, period.To, await ToSummariesAsync(shifts, cancellationToken));
    }

    private async Task<IReadOnlyList<ShiftSummary>> ToSummariesAsync(IEnumerable<CashierShift> shifts, CancellationToken cancellationToken)
    {
        var rows = new List<ShiftSummary>();
        foreach (var s in shifts) // only open shifts are added up again
            rows.Add(ToSummary(s, s.ExpectedCash ?? ExpectedCash(s, await GetEntriesAsync(s.Id, cancellationToken))));
        return rows;
    }

    public async Task<ShiftReport?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var shift = await dbContext.CashierShifts.AsNoTracking().Include(s => s.User).Include(s => s.ReviewedByUser).SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (shift is null) return null;
        var entries = await GetEntriesAsync(id, cancellationToken);
        var policy = await dbContext.GetFinancePolicyAsync(cancellationToken);
        return new ShiftReport(
            ToSummary(shift, shift.ExpectedCash ?? ExpectedCash(shift, entries)), shift.VarianceExplanation, shift.ReviewedAtUtc, shift.ReviewNote,
            Totals(entries), entries, shift.Status == ShiftStatus.Closed && MayReview(shift, policy));
    }

    public async Task<ShiftReport> OpenAsync(OpenShiftRequest request, CancellationToken cancellationToken = default)
    {
        var shift = new CashierShift { UserId = currentUser.Id, OpenedAtUtc = clock.UtcNow, OpeningCash = FinanceRules.Cents(request.OpeningCash, "opening cash", zeroAllowed: true) };
        await using (var transaction = await dbContext.BeginLockedAsync([], cancellationToken))
        {
            if (await dbContext.LockOpenShiftAsync(currentUser.Id, cancellationToken) is not null)
                throw new InvalidOperationException("You already have an open shift. Close it first.");
            dbContext.CashierShifts.Add(shift);
            await dbContext.SaveChangesAsync(cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        }
        return (await GetAsync(shift.Id, cancellationToken))!;
    }

    public async Task<ShiftReport> CloseAsync(CloseShiftRequest request, CancellationToken cancellationToken = default)
    {
        var counted = FinanceRules.Cents(request.CountedCash, "counted cash", zeroAllowed: true);
        await using (var transaction = await dbContext.BeginLockedAsync([], cancellationToken))
        {
            // From here on nobody can add to this shift.
            if (await dbContext.LockOpenShiftAsync(currentUser.Id, cancellationToken) is not { } id || id != request.ShiftId)
                throw new InvalidOperationException("This shift is not open, or is not yours.");
            var shift = await dbContext.CashierShifts.SingleAsync(s => s.Id == id, cancellationToken);
            var expected = ExpectedCash(shift, await GetEntriesAsync(id, cancellationToken));
            var explanation = FinanceRules.Text(request.Explanation);
            if (counted != expected && explanation is null)
                throw new InvalidOperationException(
                    $"The drawer should hold {expected:0.00}, so {Math.Abs(counted - expected):0.00} {(counted < expected ? "is missing" : "is too much")}. Count again, or explain the difference.");
            (shift.Status, shift.ClosedAtUtc, shift.ExpectedCash, shift.CountedCash, shift.VarianceExplanation) =
                (ShiftStatus.Closed, clock.UtcNow, expected, counted, counted == expected ? null : explanation);
            await dbContext.SaveChangesAsync(cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        }
        return (await GetAsync(request.ShiftId, cancellationToken))!;
    }

    public async Task<ShiftReport> ReviewAsync(Guid id, string? note, CancellationToken cancellationToken = default)
    {
        var userId = await dbContext.CashierShifts.Where(s => s.Id == id).Select(s => (Guid?)s.UserId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException($"Shift '{id}' not found.");
        await using (var transaction = await dbContext.BeginLockedAsync([FinanceRules.ShiftKey(userId)], cancellationToken))
        {
            var shift = await dbContext.CashierShifts.SingleAsync(s => s.Id == id, cancellationToken);
            if (shift.Status != ShiftStatus.Closed)
                throw new InvalidOperationException(shift.Status == ShiftStatus.Open ? "This shift is still open." : "This shift has already been reviewed.");
            if (!MayReview(shift, await dbContext.GetFinancePolicyAsync(cancellationToken)))
                throw new UnauthorizedAccessException("Someone else has to review your shift.");
            (shift.Status, shift.ReviewedAtUtc, shift.ReviewedByUserId, shift.ReviewNote) = (ShiftStatus.Reviewed, clock.UtcNow, currentUser.Id, FinanceRules.Text(note));
            await dbContext.SaveChangesAsync(cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        }
        return (await GetAsync(id, cancellationToken))!;
    }

    private bool MayReview(CashierShift shift, FinancePolicy policy) =>
        currentUser.Role is UserRoles.Admin or UserRoles.AccountsManager && (shift.UserId != currentUser.Id || policy.AllowOwnApproval);

    private static decimal ExpectedCash(CashierShift shift, IEnumerable<ShiftEntry> entries) =>
        shift.OpeningCash + entries.Where(e => e.Method == PaymentMethod.Cash).Sum(e => e.Amount);

    /// <summary>
    /// Payments and reversals of the shift, and cash given back in it. Refunds by card or bank leave no drawer, so they
    /// are in the report of collections and not here.
    /// </summary>
    private async Task<IReadOnlyList<ShiftEntry>> GetEntriesAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        var entries = await dbContext.Payments.AsNoTracking().Where(p => p.ShiftId == shiftId)
            .Select(p => new ShiftEntry(p.PaidAtUtc, "Payment", p.Method, p.Amount, p.InvoiceId, p.Invoice.InvoiceNumber, p.Invoice.Patient.FirstName + " " + p.Invoice.Patient.LastName))
            .ToListAsync(cancellationToken);
        entries.AddRange(await dbContext.PaymentAdjustments.AsNoTracking().Where(a => a.ShiftId == shiftId)
            .Select(a => new ShiftEntry(a.CreatedAtUtc, a.Kind, a.Payment.Method, a.Amount, a.InvoiceId, a.Invoice.InvoiceNumber, a.Invoice.Patient.FirstName + " " + a.Invoice.Patient.LastName))
            .ToListAsync(cancellationToken));
        entries.AddRange(await dbContext.Refunds.AsNoTracking().Where(r => r.ShiftId == shiftId)
            .Select(r => new ShiftEntry(r.ClosedAtUtc!.Value, r.Kind, r.ReturnMethod!, -r.Amount, r.InvoiceId, r.Invoice.InvoiceNumber, r.Invoice.Patient.FirstName + " " + r.Invoice.Patient.LastName))
            .ToListAsync(cancellationToken));
        return [.. entries.OrderBy(e => e.AtUtc)];
    }

    private static IReadOnlyList<MethodTotals> Totals(IReadOnlyList<ShiftEntry> entries) =>
        [.. entries.GroupBy(e => e.Method).OrderBy(g => g.Key).Select(g => new MethodTotals(g.Key,
            g.Where(e => e.Kind == "Payment").Sum(e => e.Amount),
            -g.Where(e => e.Kind == RefundKind.Refund).Sum(e => e.Amount),
            -g.Where(e => e.Kind == AdjustmentKind.Reversal).Sum(e => e.Amount)))];

    private static ShiftSummary ToSummary(CashierShift s, decimal expected) => new(
        s.Id, PersonName.Of(s.User), s.Status, s.OpenedAtUtc, s.ClosedAtUtc, s.OpeningCash, expected, s.CountedCash, s.CountedCash - s.ExpectedCash,
        s.ReviewedByUser is { } r ? PersonName.Of(r) : null);
}
