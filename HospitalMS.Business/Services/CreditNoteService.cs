using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>Takes amounts off issued invoices, line by line, once someone with the authority has approved it.</summary>
public interface ICreditNoteService
{
    Task<PagedResult<CreditNoteResponse>> SearchAsync(string? status, DateOnly? from, DateOnly? to, int page, CancellationToken cancellationToken = default);
    Task<CreditNoteResponse?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    /// <summary>The lines of an issued invoice and what can still be taken off them; null when there is no such invoice.</summary>
    Task<CreditableInvoice?> GetCreditableAsync(Guid invoiceId, CancellationToken cancellationToken = default);
    Task<CreditNoteResponse> RequestAsync(RequestCreditNoteRequest request, CancellationToken cancellationToken = default);
    Task<CreditNoteResponse> ApproveAsync(Guid id, string? note, CancellationToken cancellationToken = default);
    Task<CreditNoteResponse> DeclineAsync(Guid id, string? note, CancellationToken cancellationToken = default);
    Task<CreditNoteResponse> WithdrawAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class CreditNoteService(HospitalDbContext dbContext, ICurrentUser currentUser, HospitalClock clock) : ICreditNoteService
{
    private const int PageSize = 25;

    public async Task<PagedResult<CreditNoteResponse>> SearchAsync(string? status, DateOnly? from, DateOnly? to, int page, CancellationToken cancellationToken = default)
    {
        page = Math.Clamp(page, 1, 100_000);
        var query = dbContext.CreditNotes.AsNoTracking();
        if (!string.IsNullOrEmpty(status)) query = query.Where(n => n.Status == status);
        if (from is { } first) { var start = clock.Day(first).FromUtc; query = query.Where(n => n.RequestedAtUtc >= start); }
        if (to is { } last) { var end = clock.Day(last).ToUtc; query = query.Where(n => n.RequestedAtUtc < end); }
        var total = await query.CountAsync(cancellationToken);
        var rows = await Detailed(query).OrderByDescending(n => n.RequestedAtUtc).ThenBy(n => n.Id)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync(cancellationToken);
        var policy = await dbContext.GetFinancePolicyAsync(cancellationToken);
        return new([.. rows.Select(n => ToResponse(n, policy))], total, page, PageSize);
    }

    public async Task<CreditNoteResponse?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await Detailed(dbContext.CreditNotes.AsNoTracking()).SingleOrDefaultAsync(n => n.Id == id, cancellationToken) is { } note
            ? ToResponse(note, await dbContext.GetFinancePolicyAsync(cancellationToken)) : null;

    public async Task<CreditableInvoice?> GetCreditableAsync(Guid invoiceId, CancellationToken cancellationToken = default)
    {
        var invoice = await dbContext.Invoices.AsNoTracking().Include(i => i.Patient).Include(i => i.Profile)
            .Include(i => i.LineItems).ThenInclude(l => l.ChargeItem).SingleOrDefaultAsync(i => i.Id == invoiceId, cancellationToken);
        if (invoice is null) return null;
        CheckInvoice(invoice);
        // Asked for or approved: both are no longer available.
        var taken = await dbContext.CreditNoteLines
            .Where(l => l.CreditNote.InvoiceId == invoiceId && (l.CreditNote.Status == CreditNoteStatus.Requested || l.CreditNote.Status == CreditNoteStatus.Approved))
            .GroupBy(l => l.InvoiceLineItemId).Select(g => new { g.Key, Amount = g.Sum(l => l.Amount) }).ToDictionaryAsync(g => g.Key, g => g.Amount, cancellationToken);
        var shares = FinanceRules.Shares(invoice.LineItems.Select(l => (l.Id, l.TotalPrice)), invoice.TotalAmount);
        return new CreditableInvoice(invoiceId, invoice.InvoiceNumber, $"{invoice.Patient.FirstName} {invoice.Patient.LastName}",
            [.. invoice.LineItems.OrderBy(l => l.ChargeItem.Code).ThenBy(l => l.Id).Select(l => new CreditableLine(
                l.Id, l.ChargeItem.Code, l.Description, l.Quantity, shares[l.Id], Math.Max(0, shares[l.Id] - taken.GetValueOrDefault(l.Id))))],
            HospitalIdentity.From(invoice.Profile));
    }

    private static void CheckInvoice(Invoice invoice)
    {
        if (invoice.Status == InvoiceStatus.Draft) throw new InvalidOperationException("This invoice is still a draft. Change its lines instead.");
        if (invoice.Status == InvoiceStatus.Voided) throw new InvalidOperationException("This invoice is voided, so there is nothing to credit.");
    }

    public async Task<CreditNoteResponse> RequestAsync(RequestCreditNoteRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Id == Guid.Empty) throw new ArgumentException("Load the page again and repeat this.");
        if (!CreditCause.All.Contains(request.Cause)) throw new ArgumentException("Choose what the credit note is for.");
        var reason = FinanceRules.Text(request.Reason) ?? throw new ArgumentException("Enter the reason.");
        if (request.Lines is not { Count: > 0 }) throw new ArgumentException("Enter an amount for at least one line.");
        if (request.Lines.Select(l => l.LineId).Distinct().Count() != request.Lines.Count) throw new ArgumentException("Each line can be given once.");
        foreach (var line in request.Lines) FinanceRules.Cents(line.Amount, "amount of each line");

        await using (var transaction = await dbContext.BeginLockedAsync([], cancellationToken))
        {
            await dbContext.LockInvoiceAsync(request.InvoiceId, cancellationToken);
            if (await GetAsync(request.Id, cancellationToken) is { } sent)
            {
                if (sent.InvoiceId != request.InvoiceId || sent.Cause != request.Cause
                    || !sent.Lines.Select(l => (l.LineId, l.Amount)).ToHashSet().SetEquals(request.Lines.Select(l => (l.LineId, l.Amount))))
                    throw new InvalidOperationException("This form was already sent with other data. Load the page again.");
                return sent;
            }

            var invoice = await GetCreditableAsync(request.InvoiceId, cancellationToken) ?? throw new KeyNotFoundException($"Invoice '{request.InvoiceId}' not found.");
            foreach (var line in request.Lines)
            {
                var found = invoice.Lines.SingleOrDefault(l => l.LineId == line.LineId) ?? throw new ArgumentException("One of the lines is not on this invoice.");
                if (line.Amount > found.Available)
                    throw new InvalidOperationException(found.Available == 0
                        ? $"Nothing is left to credit for \"{found.Description}\"."
                        : $"Only {found.Available:0.00} can still be credited for \"{found.Description}\".");
            }
            var note = new CreditNote
            {
                Id = request.Id, Number = FinanceRules.NewNumber("CN", clock), InvoiceId = request.InvoiceId, Cause = request.Cause, Reason = reason,
                Amount = request.Lines.Sum(l => l.Amount), RequestedAtUtc = clock.UtcNow, RequestedByUserId = currentUser.Id
            };
            foreach (var line in request.Lines) note.Lines.Add(new CreditNoteLine { InvoiceLineItemId = line.LineId, Amount = line.Amount });
            dbContext.CreditNotes.Add(note);
            await dbContext.SaveChangesAsync(cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        }
        return (await GetAsync(request.Id, cancellationToken))!;
    }

    public Task<CreditNoteResponse> ApproveAsync(Guid id, string? note, CancellationToken cancellationToken = default) => ChangeAsync(id, async (credit, invoice, policy) =>
    {
        policy.CheckApproval(currentUser, credit.Amount, credit.RequestedByUserId);
        CheckInvoice(invoice);
        Decide(credit, CreditNoteStatus.Approved, note);
        credit.ProfileId = await dbContext.HospitalProfiles.MaxAsync(p => (long?)p.Id, cancellationToken);
        invoice.CreditedAmount += credit.Amount;
        invoice.Settle();
        await CloseCancelledChargesAsync(credit, cancellationToken);
        await TellAsync(credit, NotificationOutcome.Approved, cancellationToken);
    }, cancellationToken);

    /// <summary>
    /// An order that was cancelled after its invoice was issued waits on the list of accounts. Crediting it in full deals
    /// with it. The charge keeps its row, so the same care can never be charged again by itself.
    /// </summary>
    private async Task CloseCancelledChargesAsync(CreditNote credit, CancellationToken cancellationToken)
    {
        var lines = await dbContext.CreditNoteLines.Where(l => l.CreditNoteId == credit.Id).Select(l => l.InvoiceLineItemId).ToListAsync(cancellationToken);
        var charges = await dbContext.VisitCharges
            .Where(c => c.Status == VisitChargeStatus.CancelledAfterIssue && c.InvoiceLineItemId != null && lines.Contains(c.InvoiceLineItemId.Value)).ToListAsync(cancellationToken);
        if (charges.Count == 0) return;
        var left = (await GetCreditableAsync(credit.InvoiceId, cancellationToken))!.Lines.Where(l => l.Available > 0).Select(l => l.LineId).ToHashSet();
        foreach (var charge in charges.Where(c => !left.Contains(c.InvoiceLineItemId!.Value))) charge.Status = VisitChargeStatus.Removed;
    }

    public Task<CreditNoteResponse> DeclineAsync(Guid id, string? note, CancellationToken cancellationToken = default) => ChangeAsync(id, (credit, _, policy) =>
    {
        policy.CheckApproval(currentUser, credit.Amount, credit.RequestedByUserId);
        if (FinanceRules.Text(note) is null) throw new ArgumentException("Enter why it is declined.");
        Decide(credit, CreditNoteStatus.Declined, note);
        return TellAsync(credit, NotificationOutcome.Declined, cancellationToken);
    }, cancellationToken);

    public Task<CreditNoteResponse> WithdrawAsync(Guid id, CancellationToken cancellationToken = default) => ChangeAsync(id, (credit, _, _) =>
    {
        if (credit.RequestedByUserId != currentUser.Id) throw new UnauthorizedAccessException("Only the person who asked for it can withdraw it.");
        Decide(credit, CreditNoteStatus.Withdrawn, null);
        return Task.CompletedTask;
    }, cancellationToken);

    private Task TellAsync(CreditNote credit, string outcome, CancellationToken cancellationToken) =>
        dbContext.NotifyAsync(NotificationKind.CreditNoteDecided, $"{NotificationKind.CreditNoteDecided}:{credit.Id:N}", [credit.RequestedByUserId], currentUser.Id, clock.UtcNow, cancellationToken, credit.Id, outcome: outcome);

    private async Task<CreditNoteResponse> ChangeAsync(Guid id, Func<CreditNote, Invoice, FinancePolicy, Task> change, CancellationToken cancellationToken)
    {
        var invoiceId = await dbContext.CreditNotes.Where(n => n.Id == id).Select(n => (Guid?)n.InvoiceId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException($"Credit note '{id}' not found.");
        await using (var transaction = await dbContext.BeginLockedAsync([], cancellationToken))
        {
            await dbContext.LockSharedAsync(HospitalSettingsService.ProfileLock, cancellationToken);
            await dbContext.LockInvoiceAsync(invoiceId, cancellationToken);
            var invoice = await dbContext.Invoices.SingleAsync(i => i.Id == invoiceId, cancellationToken);
            var credit = await dbContext.CreditNotes.SingleAsync(n => n.Id == id, cancellationToken);
            if (credit.Status != CreditNoteStatus.Requested) throw new InvalidOperationException("This has already been decided.");
            await change(credit, invoice, await dbContext.GetFinancePolicyAsync(cancellationToken));
            await dbContext.SaveChangesAsync(cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        }
        return (await GetAsync(id, cancellationToken))!;
    }

    private void Decide(CreditNote credit, string status, string? note) =>
        (credit.Status, credit.DecisionNote, credit.DecidedAtUtc, credit.DecidedByUserId) = (status, FinanceRules.Text(note), clock.UtcNow, currentUser.Id);

    private static IQueryable<CreditNote> Detailed(IQueryable<CreditNote> query) => query
        .Include(n => n.Invoice).ThenInclude(i => i.Patient).Include(n => n.Lines).ThenInclude(l => l.InvoiceLineItem).ThenInclude(l => l.ChargeItem)
        .Include(n => n.RequestedByUser).Include(n => n.DecidedByUser).Include(n => n.Profile);

    private CreditNoteResponse ToResponse(CreditNote n, FinancePolicy policy) => new(
        n.Id, n.Number, n.Status, n.Cause, n.Reason, n.Amount,
        n.InvoiceId, n.Invoice.InvoiceNumber, $"{n.Invoice.Patient.FirstName} {n.Invoice.Patient.LastName}", n.Invoice.Patient.MedicalRecordNumber,
        n.RequestedAtUtc, PersonName.Of(n.RequestedByUser), n.DecidedAtUtc, n.DecidedByUser is { } d ? PersonName.Of(d) : null, n.DecisionNote,
        [.. n.Lines.OrderBy(l => l.InvoiceLineItem.ChargeItem.Code).ThenBy(l => l.Id)
            .Select(l => new CreditNoteLineResponse(l.InvoiceLineItemId, l.InvoiceLineItem.ChargeItem.Code, l.InvoiceLineItem.Description, l.Amount))],
        HospitalIdentity.From(n.Profile),
        n.Status == CreditNoteStatus.Requested && policy.WhyNotApprove(currentUser, n.Amount, n.RequestedByUserId) is null,
        n.Status == CreditNoteStatus.Requested && n.RequestedByUserId == currentUser.Id);
}
