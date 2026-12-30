using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>
/// Giving payments back and undoing wrong ones: someone asks, someone else approves, which changes the balance, and for a
/// refund someone confirms that the money went back. No payment provider is contacted.
/// </summary>
public interface IRefundService
{
    Task<PagedResult<RefundResponse>> SearchAsync(string? status, DateOnly? from, DateOnly? to, int page, CancellationToken cancellationToken = default);
    Task<RefundResponse?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<RefundResponse> RequestAsync(RequestRefundRequest request, CancellationToken cancellationToken = default);
    Task<RefundResponse> ApproveAsync(Guid id, string? note, CancellationToken cancellationToken = default);
    Task<RefundResponse> DeclineAsync(Guid id, string? note, CancellationToken cancellationToken = default);
    Task<RefundResponse> WithdrawAsync(Guid id, CancellationToken cancellationToken = default);
    /// <summary>Confirms that the money went back, or that it could not.</summary>
    Task<RefundResponse> CloseAsync(Guid id, CloseRefundRequest request, CancellationToken cancellationToken = default);
}

public sealed class RefundService(HospitalDbContext dbContext, ICurrentUser currentUser, HospitalClock clock) : IRefundService
{
    private const int PageSize = 25;

    public async Task<PagedResult<RefundResponse>> SearchAsync(string? status, DateOnly? from, DateOnly? to, int page, CancellationToken cancellationToken = default)
    {
        page = Math.Clamp(page, 1, 100_000);
        var query = dbContext.Refunds.AsNoTracking();
        if (!string.IsNullOrEmpty(status)) query = query.Where(r => r.Status == status);
        if (from is { } first) { var start = clock.Day(first).FromUtc; query = query.Where(r => r.RequestedAtUtc >= start); }
        if (to is { } last) { var end = clock.Day(last).ToUtc; query = query.Where(r => r.RequestedAtUtc < end); }
        var total = await query.CountAsync(cancellationToken);
        var rows = await Detailed(query).OrderByDescending(r => r.RequestedAtUtc).ThenBy(r => r.Id)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync(cancellationToken);
        var policy = await dbContext.GetFinancePolicyAsync(cancellationToken);
        return new([.. rows.Select(r => ToResponse(r, policy))], total, page, PageSize);
    }

    public async Task<RefundResponse?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await Detailed(dbContext.Refunds.AsNoTracking()).SingleOrDefaultAsync(r => r.Id == id, cancellationToken) is { } refund
            ? ToResponse(refund, await dbContext.GetFinancePolicyAsync(cancellationToken)) : null;

    public async Task<RefundResponse> RequestAsync(RequestRefundRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Id == Guid.Empty) throw new ArgumentException("Load the page again and repeat this.");
        if (!RefundKind.All.Contains(request.Kind)) throw new ArgumentException("Choose a refund or a reversal.");
        var reason = FinanceRules.Text(request.Reason) ?? throw new ArgumentException("Enter the reason.");
        var amount = FinanceRules.Cents(request.Amount, "amount");
        var invoiceId = await dbContext.Payments.Where(p => p.Id == request.PaymentId).Select(p => (Guid?)p.InvoiceId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException($"Payment '{request.PaymentId}' not found.");

        await using (var transaction = await dbContext.BeginLockedAsync([], cancellationToken))
        {
            await dbContext.LockInvoiceAsync(invoiceId, cancellationToken);
            if (await dbContext.Refunds.AsNoTracking().SingleOrDefaultAsync(r => r.Id == request.Id, cancellationToken) is { } sent)
            {
                if ((sent.PaymentId, sent.Kind, sent.Amount, sent.RequestedByUserId) != (request.PaymentId, request.Kind, amount, currentUser.Id))
                    throw new InvalidOperationException("This form was already sent with other data. Load the page again.");
                return (await GetAsync(request.Id, cancellationToken))!;
            }

            var payment = await dbContext.Payments.AsNoTracking().Where(p => p.Id == request.PaymentId).Select(p => new
            {
                p.Amount, p.CurrencyAmount,
                CurrencyLeft = p.CurrencyAmount - dbContext.Refunds
                    .Where(r => r.PaymentId == p.Id && (r.Status == RefundStatus.Requested || r.Status == RefundStatus.Approved || r.Status == RefundStatus.Returned))
                    .Sum(r => r.CurrencyAmount ?? 0),
                Left = p.Amount + p.Adjustments.Sum(a => a.Amount)
                    - dbContext.Refunds.Where(r => r.PaymentId == p.Id && r.Status == RefundStatus.Requested).Sum(r => r.Amount)
            }).SingleAsync(cancellationToken);
            if (request.Kind == RefundKind.Reversal && (amount != payment.Amount || payment.Left != payment.Amount))
                throw new InvalidOperationException(payment.Left != payment.Amount
                    ? "Part of this payment was already given back, or that is being asked for. It can no longer be reversed."
                    : "A payment is reversed as a whole. Use a refund for part of it.");
            if (amount > payment.Left)
                throw new InvalidOperationException(payment.Left <= 0
                    ? "Nothing of this payment is left to give back."
                    : $"Only {payment.Left:0.00} of this payment can still be given back.");

            decimal? currencyAmount = payment.CurrencyAmount is { } paid
                ? Conversion.GivesBack(payment.Amount, paid, payment.CurrencyLeft!.Value, payment.Left - amount) : null;
            if (currencyAmount == 0) throw new ArgumentException("This amount is too small to give back in the currency of the payment.");

            dbContext.Refunds.Add(new Refund
            {
                Id = request.Id, Number = FinanceRules.NewNumber(request.Kind == RefundKind.Refund ? "RFD" : "REV", clock), Kind = request.Kind,
                InvoiceId = invoiceId, PaymentId = request.PaymentId, Amount = amount, CurrencyAmount = currencyAmount, Reason = reason,
                RequestedAtUtc = clock.UtcNow, RequestedByUserId = currentUser.Id
            });
            await dbContext.SaveChangesAsync(cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        }
        return (await GetAsync(request.Id, cancellationToken))!;
    }

    public Task<RefundResponse> ApproveAsync(Guid id, string? note, CancellationToken cancellationToken = default) => ChangeAsync(id, async (refund, invoice, policy) =>
    {
        if (refund.Status != RefundStatus.Requested) throw Decided();
        policy.CheckApproval(currentUser, refund.Amount, refund.RequestedByUserId);
        Decide(refund, RefundStatus.Approved, note);
        refund.ProfileId = await dbContext.HospitalProfiles.MaxAsync(p => (long?)p.Id, cancellationToken);

        var payment = await dbContext.Payments.AsNoTracking().SingleAsync(p => p.Id == refund.PaymentId, cancellationToken);
        // A closed drawer was counted without the money that never was there, so only an open shift changes.
        var shift = refund.Kind == RefundKind.Reversal && await dbContext.CashierShifts.AnyAsync(s => s.Id == payment.ShiftId && s.Status == ShiftStatus.Open, cancellationToken)
            ? payment.ShiftId : null;
        Post(refund, invoice, refund.Kind == RefundKind.Refund ? AdjustmentKind.Refund : AdjustmentKind.Reversal, -refund.Amount, shift);
        await TellAsync(refund, NotificationOutcome.Approved, cancellationToken);
    }, cancellationToken);

    public Task<RefundResponse> DeclineAsync(Guid id, string? note, CancellationToken cancellationToken = default) => ChangeAsync(id, (refund, _, policy) =>
    {
        if (refund.Status != RefundStatus.Requested) throw Decided();
        policy.CheckApproval(currentUser, refund.Amount, refund.RequestedByUserId);
        if (FinanceRules.Text(note) is null) throw new ArgumentException("Enter why it is declined.");
        Decide(refund, RefundStatus.Declined, note);
        return TellAsync(refund, NotificationOutcome.Declined, cancellationToken);
    }, cancellationToken);

    public Task<RefundResponse> WithdrawAsync(Guid id, CancellationToken cancellationToken = default) => ChangeAsync(id, (refund, _, _) =>
    {
        if (refund.Status != RefundStatus.Requested) throw Decided();
        if (refund.RequestedByUserId != currentUser.Id) throw new UnauthorizedAccessException("Only the person who asked for it can withdraw it.");
        Decide(refund, RefundStatus.Withdrawn, null);
        return Task.CompletedTask;
    }, cancellationToken);

    public Task<RefundResponse> CloseAsync(Guid id, CloseRefundRequest request, CancellationToken cancellationToken = default) => ChangeAsync(id, async (refund, invoice, policy) =>
    {
        if (refund.Kind != RefundKind.Refund || refund.Status != RefundStatus.Approved)
            throw new InvalidOperationException(refund.Status == RefundStatus.Returned ? "This money was already given back." : "There is no money to give back for this.");
        var note = FinanceRules.Text(request.Note);
        if (request.Failed)
        {
            // It takes back an approval, so it needs the same authority. Whoever asked for the refund may be the one who finds out.
            policy.CheckApproval(currentUser, refund.Amount, Guid.Empty);
            if (note is null) throw new ArgumentException("Enter why the money could not be given back.");
            Post(refund, invoice, AdjustmentKind.RefundFailed, refund.Amount, null);
        }
        else
        {
            var shift = await dbContext.LockOpenShiftAsync(currentUser.Id, cancellationToken);
            var method = request.Method ?? "";
            policy.CheckMethod(method, shift);
            var reference = FinanceRules.Text(request.Reference, 100);
            if (method == PaymentMethod.Cash)
            {
                var taken = await dbContext.Payments.Where(p => p.Id == refund.PaymentId).Select(p => new { p.Method, p.RecordedByUserId }).SingleAsync(cancellationToken);
                if (!policy.RefundOwnCash && taken.Method == PaymentMethod.Cash && taken.RecordedByUserId == currentUser.Id)
                    throw new UnauthorizedAccessException("You took this payment yourself, so someone else has to give the cash back.");
                refund.ShiftId = shift;
            }
            else if (reference is null) throw new ArgumentException("Enter the reference of the bank, card or payment provider that shows that the money went back.");
            (refund.ReturnMethod, refund.ReturnReference) = (method, reference);
        }
        (refund.Status, refund.CloseNote, refund.ClosedAtUtc, refund.ClosedByUserId) =
            (request.Failed ? RefundStatus.Failed : RefundStatus.Returned, note, clock.UtcNow, currentUser.Id);
    }, cancellationToken);

    private Task TellAsync(Refund refund, string outcome, CancellationToken cancellationToken) =>
        dbContext.NotifyAsync(NotificationKind.RefundDecided, $"{NotificationKind.RefundDecided}:{refund.Id:N}", [refund.RequestedByUserId], currentUser.Id, clock.UtcNow, cancellationToken, refund.Id, outcome: outcome);

    /// <summary>Waits for its turn on the shifts and the invoice, reads everything afresh and saves all or nothing.</summary>
    private async Task<RefundResponse> ChangeAsync(Guid id, Func<Refund, Invoice, FinancePolicy, Task> change, CancellationToken cancellationToken)
    {
        var found = await dbContext.Refunds.Where(r => r.Id == id).Select(r => new { r.InvoiceId, r.Payment.RecordedByUserId }).SingleOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException($"Refund '{id}' not found.");
        // Both the cashier who took the payment and the one who gives it back may be about to count their drawer.
        await using (var transaction = await dbContext.BeginLockedAsync(
            [FinanceRules.ShiftKey(found.RecordedByUserId), FinanceRules.ShiftKey(currentUser.Id)], cancellationToken))
        {
            await dbContext.LockSharedAsync(HospitalSettingsService.ProfileLock, cancellationToken);
            await dbContext.LockInvoiceAsync(found.InvoiceId, cancellationToken);
            var invoice = await dbContext.Invoices.SingleAsync(i => i.Id == found.InvoiceId, cancellationToken);
            var refund = await dbContext.Refunds.SingleAsync(r => r.Id == id, cancellationToken);
            await change(refund, invoice, await dbContext.GetFinancePolicyAsync(cancellationToken));
            await dbContext.SaveChangesAsync(cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        }
        return (await GetAsync(id, cancellationToken))!;
    }

    private void Post(Refund refund, Invoice invoice, string kind, decimal amount, Guid? shiftId)
    {
        dbContext.PaymentAdjustments.Add(new PaymentAdjustment
        {
            PaymentId = refund.PaymentId, InvoiceId = invoice.Id, RefundId = refund.Id, Kind = kind, Amount = amount,
            ShiftId = shiftId, CreatedAtUtc = clock.UtcNow, CreatedByUserId = currentUser.Id
        });
        invoice.PaidAmount += amount;
        invoice.Settle();
    }

    private void Decide(Refund refund, string status, string? note) =>
        (refund.Status, refund.DecisionNote, refund.DecidedAtUtc, refund.DecidedByUserId) = (status, FinanceRules.Text(note), clock.UtcNow, currentUser.Id);

    private static InvalidOperationException Decided() => new("This has already been decided.");

    private static IQueryable<Refund> Detailed(IQueryable<Refund> query) => query
        .Include(r => r.Invoice).ThenInclude(i => i.Patient).Include(r => r.Payment).ThenInclude(p => p.RecordedByUser)
        .Include(r => r.RequestedByUser).Include(r => r.DecidedByUser).Include(r => r.ClosedByUser).Include(r => r.Profile);

    private RefundResponse ToResponse(Refund r, FinancePolicy policy) => new(
        r.Id, r.Number, r.Kind, r.Status, r.Amount, r.Reason,
        r.InvoiceId, r.Invoice.InvoiceNumber, $"{r.Invoice.Patient.FirstName} {r.Invoice.Patient.LastName}", r.Invoice.Patient.MedicalRecordNumber,
        r.PaymentId, r.Payment.Amount, r.Payment.Method, r.Payment.PaidAtUtc, PersonName.Of(r.Payment.RecordedByUser),
        r.RequestedAtUtc, PersonName.Of(r.RequestedByUser), r.DecidedAtUtc, r.DecidedByUser is { } d ? PersonName.Of(d) : null, r.DecisionNote,
        r.ClosedAtUtc, r.ClosedByUser is { } c ? PersonName.Of(c) : null, r.ReturnMethod, r.ReturnReference, r.CloseNote, r.ShiftId,
        HospitalIdentity.From(r.Profile),
        r.Status == RefundStatus.Requested && policy.WhyNotApprove(currentUser, r.Amount, r.RequestedByUserId) is null,
        r.Status == RefundStatus.Requested && r.RequestedByUserId == currentUser.Id,
        r.Status == RefundStatus.Approved && r.Kind == RefundKind.Refund,
        r.Payment.Currency, r.CurrencyAmount, r.Payment.CurrencyAmount, r.Payment.ExchangeRate);
}
