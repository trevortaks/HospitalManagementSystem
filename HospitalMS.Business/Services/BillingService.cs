using HospitalMS.Business.Models;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public sealed class BillingService(HospitalDbContext dbContext) : IBillingService
{
    // ── Charge Items ─────────────────────────────────────────────────────────

    public async Task<IReadOnlyList<ChargeItemResponse>> GetAllChargeItemsAsync(bool? activeOnly = null, CancellationToken cancellationToken = default)
    {
        var query = dbContext.ChargeItems.AsNoTracking().AsQueryable();
        if (activeOnly == true) query = query.Where(c => c.IsActive);
        var items = await query.OrderBy(c => c.Code).ToListAsync(cancellationToken);
        return items.Select(ToChargeItemResponse).ToArray();
    }

    public async Task<ChargeItemResponse?> GetChargeItemByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await dbContext.ChargeItems.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        return item is null ? null : ToChargeItemResponse(item);
    }

    public async Task<ChargeItemResponse> CreateChargeItemAsync(CreateChargeItemRequest request, CancellationToken cancellationToken = default)
    {
        var item = new ChargeItem
        {
            Code = request.Code,
            Description = request.Description,
            Category = request.Category,
            UnitPrice = request.UnitPrice,
            IsActive = request.IsActive
        };
        dbContext.ChargeItems.Add(item);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToChargeItemResponse(item);
    }

    public async Task<ChargeItemResponse> UpdateChargeItemAsync(Guid id, UpdateChargeItemRequest request, CancellationToken cancellationToken = default)
    {
        var item = await dbContext.ChargeItems.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"Charge item '{id}' not found.");
        item.Description = request.Description;
        item.Category = request.Category;
        item.UnitPrice = request.UnitPrice;
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToChargeItemResponse(item);
    }

    public async Task<ChargeItemResponse> ToggleChargeItemActiveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await dbContext.ChargeItems.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"Charge item '{id}' not found.");
        item.IsActive = !item.IsActive;
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToChargeItemResponse(item);
    }

    // ── Invoices ─────────────────────────────────────────────────────────────

    public async Task<IReadOnlyList<InvoiceResponse>> GetAllInvoicesAsync(Guid? patientId = null, string? status = null, CancellationToken cancellationToken = default)
    {
        var query = DetailedInvoices();

        if (patientId.HasValue) query = query.Where(i => i.PatientId == patientId.Value);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(i => i.Status == status);

        var invoices = await query.OrderByDescending(i => i.CreatedAtUtc).ToListAsync(cancellationToken);
        return invoices.Select(ToInvoiceResponse).ToArray();
    }

    private IQueryable<Invoice> DetailedInvoices() => dbContext.Invoices.AsNoTracking()
            .Include(i => i.Patient)
            .Include(i => i.CreatedByUser)
            .Include(i => i.LineItems).ThenInclude(li => li.ChargeItem)
            .Include(i => i.Payments).ThenInclude(p => p.RecordedByUser);

    public async Task<PagedResult<InvoiceResponse>> SearchInvoicesAsync(ListQuery list, CancellationToken cancellationToken = default)
    {
        var query = DetailedInvoices();
        if (list.PatientId is { } patientId) query = query.Where(x => x.PatientId == patientId);
        if (!string.IsNullOrWhiteSpace(list.Status)) query = query.Where(x => x.Status == list.Status);
        foreach (var word in Paging.Words(list.Text))
            query = query.Where(x =>
                x.Patient.FirstName.ToLower().Contains(word) || x.Patient.LastName.ToLower().Contains(word)
                || x.Patient.MedicalRecordNumber.ToLower().Contains(word)
                || x.InvoiceNumber.ToLower().Contains(word));

        var sorted = list.Sort switch
        {
            "patient" => query.By(x => x.Patient.LastName, list.Desc).Then(x => x.Patient.FirstName, list.Desc),
            "number" => query.By(x => x.InvoiceNumber, list.Desc),
            "total" => query.By(x => x.TotalAmount, list.Desc),
            "paid" => query.By(x => x.PaidAmount, list.Desc),
            "due" => query.By(x => x.DueDate, list.Desc),
            "status" => query.By(x => x.Status, list.Desc),
            "date" => query.By(x => x.CreatedAtUtc, list.Desc),
            _ => query.OrderByDescending(x => x.CreatedAtUtc)
        };
        return await sorted.ToPageAsync(list.Page, list.PageSize, ToInvoiceResponse, cancellationToken);
    }

    /// <summary>
    /// The profile that a document gets for good. Call inside a transaction: until it ends, the profile and
    /// with it the currency cannot change.
    /// </summary>
    private async Task<long?> GetProfileIdAsync(CancellationToken cancellationToken)
    {
        await dbContext.LockSharedAsync(HospitalSettingsService.ProfileLock, cancellationToken);
        return await dbContext.HospitalProfiles.MaxAsync(p => (long?)p.Id, cancellationToken);
    }

    /// <summary>Null on a draft: it is not issued yet and shows the hospital's present details.</summary>
    private static HospitalIdentity? IssuerOf(Invoice i) =>
        i.Status == InvoiceStatus.Draft ? null : HospitalIdentity.From(i.Profile);

    public async Task<InvoiceResponse?> GetInvoiceByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var invoice = await LoadInvoiceAsync(id, cancellationToken);
        if (invoice is null) return null;
        var automatic = await dbContext.VisitCharges.Where(c => c.InvoiceId == id && c.InvoiceLineItemId != null)
            .Select(c => c.InvoiceLineItemId!.Value).ToListAsync(cancellationToken);
        var response = ToInvoiceResponse(invoice);
        return response with { Issuer = IssuerOf(invoice), LineItems = [.. response.LineItems.Select(l => l with { IsAutomatic = automatic.Contains(l.Id) })] };
    }

    public async Task<InvoiceResponse> CreateInvoiceAsync(CreateInvoiceRequest request, CancellationToken cancellationToken = default)
    {
        var invoice = new Invoice
        {
            InvoiceNumber = NewInvoiceNumber(),
            PatientId = request.PatientId,
            EncounterId = request.EncounterId,
            CreatedByUserId = request.CreatedByUserId,
            DueDate = request.DueDate,
            Notes = request.Notes
        };
        dbContext.Invoices.Add(invoice);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToInvoiceResponse(await LoadInvoiceAsync(invoice.Id, cancellationToken)!);
    }

    public async Task<InvoiceResponse> UpdateInvoiceAsync(Guid id, UpdateInvoiceRequest request, CancellationToken cancellationToken = default)
    {
        var invoice = await dbContext.Invoices.Include(i => i.LineItems).FirstOrDefaultAsync(i => i.Id == id, cancellationToken)
            ?? throw new KeyNotFoundException($"Invoice '{id}' not found.");

        if (invoice.Status != InvoiceStatus.Draft)
            throw new InvalidOperationException("Only draft invoices can be edited.");

        invoice.DiscountAmount = request.DiscountAmount;
        invoice.TaxAmount = request.TaxAmount;
        invoice.DueDate = request.DueDate;
        invoice.Notes = request.Notes;
        invoice.UpdatedAtUtc = DateTime.UtcNow;
        RecalculateTotals(invoice);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToInvoiceResponse(await LoadInvoiceAsync(id, cancellationToken)!);
    }

    public async Task<InvoiceResponse> AddLineItemAsync(Guid invoiceId, AddLineItemRequest request, CancellationToken cancellationToken = default)
    {
        var invoice = await dbContext.Invoices
            .Include(i => i.LineItems)
            .FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken)
            ?? throw new KeyNotFoundException($"Invoice '{invoiceId}' not found.");

        if (invoice.Status != InvoiceStatus.Draft)
            throw new InvalidOperationException("Line items can only be added to draft invoices.");

        var chargeItem = await dbContext.ChargeItems.FindAsync([request.ChargeItemId], cancellationToken)
            ?? throw new KeyNotFoundException($"Charge item '{request.ChargeItemId}' not found.");

        var lineItem = new InvoiceLineItem
        {
            InvoiceId = invoiceId,
            ChargeItemId = chargeItem.Id,
            Description = chargeItem.Description,
            Quantity = request.Quantity,
            UnitPrice = chargeItem.UnitPrice,
            TotalPrice = chargeItem.UnitPrice * request.Quantity
        };
        dbContext.InvoiceLineItems.Add(lineItem);
        RecalculateTotals(invoice);
        invoice.UpdatedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToInvoiceResponse(await LoadInvoiceAsync(invoiceId, cancellationToken)!);
    }

    public async Task<InvoiceResponse> RemoveLineItemAsync(Guid invoiceId, Guid lineItemId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.BeginLockedAsync([], cancellationToken);
        await dbContext.LockInvoiceAsync(invoiceId, cancellationToken);
        var invoice = await dbContext.Invoices
            .Include(i => i.LineItems)
            .FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken)
            ?? throw new KeyNotFoundException($"Invoice '{invoiceId}' not found.");

        if (invoice.Status != InvoiceStatus.Draft)
            throw new InvalidOperationException("Line items can only be removed from draft invoices.");

        var lineItem = invoice.LineItems.FirstOrDefault(li => li.Id == lineItemId)
            ?? throw new KeyNotFoundException($"Line item '{lineItemId}' not found.");

        dbContext.InvoiceLineItems.Remove(lineItem);
        invoice.LineItems.Remove(lineItem);
        // Accounts decided not to charge it, so it does not come back.
        if (await dbContext.VisitCharges.FirstOrDefaultAsync(c => c.InvoiceLineItemId == lineItemId, cancellationToken) is { } charge)
            (charge.Status, charge.InvoiceLineItemId) = (VisitChargeStatus.Removed, null);
        RecalculateTotals(invoice);
        invoice.UpdatedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return ToInvoiceResponse(await LoadInvoiceAsync(invoiceId, cancellationToken)!);
    }

    public async Task<InvoiceResponse> IssueInvoiceAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.BeginLockedAsync([], cancellationToken);
        var profileId = await GetProfileIdAsync(cancellationToken);
        var invoice = await dbContext.Invoices
            .Include(i => i.LineItems)
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken)
            ?? throw new KeyNotFoundException($"Invoice '{id}' not found.");

        if (invoice.Status != InvoiceStatus.Draft)
            throw new InvalidOperationException("Only draft invoices can be issued.");

        if (!invoice.LineItems.Any())
            throw new InvalidOperationException("Cannot issue an invoice with no line items.");

        (invoice.Status, invoice.ProfileId) = (InvoiceStatus.Issued, profileId);
        invoice.UpdatedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return ToInvoiceResponse(await LoadInvoiceAsync(id, cancellationToken)!);
    }

    public async Task<InvoiceResponse> VoidInvoiceAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.BeginLockedAsync([], cancellationToken);
        await dbContext.LockInvoiceAsync(id, cancellationToken);
        var invoice = await dbContext.Invoices.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"Invoice '{id}' not found.");

        if (invoice.Status == InvoiceStatus.Paid)
            throw new InvalidOperationException("Cannot void a fully paid invoice.");

        if (invoice.Status == InvoiceStatus.Voided)
            throw new InvalidOperationException("Invoice is already voided.");

        invoice.Status = InvoiceStatus.Voided;
        // What was done is still to be paid, unless accounts decide otherwise.
        foreach (var charge in await dbContext.VisitCharges.Where(c => c.InvoiceId == id && c.InvoiceLineItemId != null).ToListAsync(cancellationToken))
        {
            charge.Status = charge.Status == VisitChargeStatus.Billed ? VisitChargeStatus.Open : VisitChargeStatus.Removed;
            charge.InvoiceLineItemId = null;
        }
        invoice.UpdatedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return ToInvoiceResponse(await LoadInvoiceAsync(id, cancellationToken)!);
    }

    // ── Payments ─────────────────────────────────────────────────────────────

    public async Task<InvoiceResponse> RecordPaymentAsync(RecordPaymentRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Amount <= 0)
            throw new ArgumentException("Payment amount must be greater than zero.");

        // Two payments recorded at once must both count: the invoice's concurrency token makes the
        // second save fail on the stale PaidAmount, and the retry re-reads it.
        await dbContext.SaveWithRetryAsync(async ct =>
        {
            await using var transaction = await dbContext.BeginLockedAsync([], ct);
            var profileId = await GetProfileIdAsync(ct);
            var invoice = await dbContext.Invoices.Include(i => i.Profile).FirstOrDefaultAsync(i => i.Id == request.InvoiceId, ct)
                ?? throw new KeyNotFoundException($"Invoice '{request.InvoiceId}' not found.");

            if (invoice.Status is InvoiceStatus.Voided or InvoiceStatus.Draft)
                throw new InvalidOperationException($"Cannot record payment on a {invoice.Status.ToLowerInvariant()} invoice.");

            // Also catches the same payment sent twice.
            var balance = invoice.TotalAmount - invoice.PaidAmount;
            if (request.Amount > balance)
                throw new InvalidOperationException(balance <= 0
                    ? "This invoice is already paid."
                    : $"Only {HospitalIdentity.From(invoice.Profile).Money(balance)} is still to be paid. Record that amount and give the rest back as change.");

            var payment = new Payment
            {
                InvoiceId = request.InvoiceId,
                ProfileId = profileId,
                RecordedByUserId = request.RecordedByUserId,
                Amount = request.Amount,
                Method = request.Method,
                ReferenceNumber = request.ReferenceNumber,
                Notes = request.Notes
            };
            dbContext.Payments.Add(payment);

            invoice.PaidAmount += request.Amount;
            invoice.Status = invoice.PaidAmount >= invoice.TotalAmount
                ? InvoiceStatus.Paid
                : InvoiceStatus.PartiallyPaid;
            invoice.UpdatedAtUtc = DateTime.UtcNow;
            await dbContext.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            return true;
        }, cancellationToken);
        return ToInvoiceResponse(await LoadInvoiceAsync(request.InvoiceId, cancellationToken)!);
    }

    public async Task<PaymentReceipt?> GetReceiptAsync(Guid invoiceId, Guid paymentId, CancellationToken cancellationToken = default)
    {
        if (await GetInvoiceByIdAsync(invoiceId, cancellationToken) is not { } invoice) return null;
        var payments = invoice.Payments.OrderBy(p => p.PaidAtUtc).ThenBy(p => p.Id).ToList();
        var index = payments.FindIndex(p => p.Id == paymentId);
        if (index < 0) return null;
        var payment = payments[index];
        var before = payments.Take(index).Sum(p => p.Amount);
        var by = await dbContext.Payments.Where(p => p.Id == paymentId)
            .Select(p => new { p.RecordedByUser.FirstName, p.RecordedByUser.LastName, p.Profile }).SingleAsync(cancellationToken);
        var name = $"{by.FirstName} {by.LastName}".Trim();
        return new PaymentReceipt(
            $"RCT-{payment.PaidAtUtc:yyyyMMdd}-{payment.Id.ToString("N")[..8].ToUpperInvariant()}",
            invoice.Id, invoice.InvoiceNumber, invoice.PatientName, invoice.PatientMrn,
            payment.Amount, payment.Method, payment.ReferenceNumber, name.Length > 0 ? name : payment.RecordedByName, payment.PaidAtUtc,
            invoice.TotalAmount, before, invoice.TotalAmount - before - payment.Amount, invoice.Status == InvoiceStatus.Voided,
            HospitalIdentity.From(by.Profile));
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    internal static string NewInvoiceNumber() => $"INV-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..22].ToUpperInvariant();

    internal static void RecalculateTotals(Invoice invoice)
    {
        invoice.SubtotalAmount = invoice.LineItems.Sum(li => li.TotalPrice);
        invoice.TotalAmount = invoice.SubtotalAmount - invoice.DiscountAmount + invoice.TaxAmount;
    }

    private async Task<Invoice?> LoadInvoiceAsync(Guid id, CancellationToken cancellationToken) =>
        await dbContext.Invoices
            .AsNoTracking()
            .Include(i => i.Patient)
            .Include(i => i.Profile)
            .Include(i => i.CreatedByUser)
            .Include(i => i.LineItems).ThenInclude(li => li.ChargeItem)
            .Include(i => i.Payments).ThenInclude(p => p.RecordedByUser)
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

    private static ChargeItemResponse ToChargeItemResponse(ChargeItem c) =>
        new(c.Id, c.Code, c.Description, c.Category, c.UnitPrice, c.IsActive, c.CreatedAtUtc);

    private static InvoiceResponse ToInvoiceResponse(Invoice i) => new(
        i.Id, i.InvoiceNumber,
        i.PatientId, $"{i.Patient.FirstName} {i.Patient.LastName}", i.Patient.MedicalRecordNumber,
        i.EncounterId, i.Status,
        i.SubtotalAmount, i.DiscountAmount, i.TaxAmount, i.TotalAmount, i.PaidAmount,
        i.TotalAmount - i.PaidAmount,
        i.DueDate, i.Notes,
        i.CreatedByUser.Username,
        i.CreatedAtUtc, i.UpdatedAtUtc,
        i.LineItems.Select(li => new InvoiceLineItemResponse(
            li.Id, li.ChargeItemId, li.ChargeItem.Code,
            li.Description, li.Quantity, li.UnitPrice, li.TotalPrice)).ToArray(),
        i.Payments.Select(p => new PaymentResponse(
            p.Id, p.InvoiceId, p.Amount, p.Method,
            p.ReferenceNumber, p.Notes,
            p.RecordedByUser.Username, p.PaidAtUtc)).ToArray());
}
