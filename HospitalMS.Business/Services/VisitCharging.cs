using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>
/// Puts care on the draft invoice of its visit, in the transaction that records the care, so that both are saved
/// or neither is. Accounts check the draft and issue it; nothing is owed before that. Nothing is saved here.
/// </summary>
internal static class VisitCharging
{
    /// <summary>
    /// Charges one thing once. Does nothing when no price is set for its source, so a hospital that does not use
    /// automatic charges sees no change. A missing price is no reason to stop the care: accounts find it in a list.
    /// </summary>
    public static async Task ChargeAsync(
        this HospitalDbContext dbContext, string source, Guid sourceId, string priceKey, Guid encounterId,
        string description, int quantity, Guid userId, CancellationToken cancellationToken)
    {
        if (!await dbContext.AutomaticPrices.AnyAsync(p => p.Source == source, cancellationToken)) return;
        if (await GetVisitAsync(dbContext, encounterId, cancellationToken) is not { } visit) return; // saving the order reports it

        await dbContext.LockAsync(visit.Key, cancellationToken);
        if (await dbContext.VisitCharges.AnyAsync(c => c.Source == source && c.SourceId == sourceId, cancellationToken)) return;

        var charge = new VisitCharge
        {
            Source = source,
            SourceId = sourceId,
            PriceKey = priceKey,
            EncounterId = encounterId,
            PatientId = visit.PatientId,
            Description = description.Length > 300 ? description[..300] : description,
            Quantity = quantity,
            CreatedByUserId = userId
        };
        dbContext.VisitCharges.Add(charge);
        if (await dbContext.FindPriceAsync(charge, cancellationToken) is { } price)
            await dbContext.BillAsync(charge, price, visit, userId, cancellationToken);
    }

    /// <summary>A visit has one consultation, however many encounters are opened and closed for its appointment.</summary>
    public static Task ChargeConsultationAsync(this HospitalDbContext dbContext, ClinicalEncounter encounter, Guid userId, CancellationToken cancellationToken) =>
        dbContext.ChargeAsync(ChargeSource.Consultation, encounter.AppointmentId ?? encounter.Id, encounter.EncounterType, encounter.Id,
            encounter.EncounterType, 1, userId, cancellationToken);

    /// <summary>
    /// Takes the charge of a cancelled order off its draft invoice. An issued invoice is not changed: accounts are told instead.
    /// </summary>
    public static async Task RemoveChargeAsync(
        this HospitalDbContext dbContext, string source, Guid sourceId, CancellationToken cancellationToken)
    {
        var encounterId = await dbContext.VisitCharges.Where(c => c.Source == source && c.SourceId == sourceId)
            .Select(c => (Guid?)c.EncounterId).SingleOrDefaultAsync(cancellationToken);
        if (encounterId is null || await GetVisitAsync(dbContext, encounterId.Value, cancellationToken) is not { } visit) return;

        await dbContext.LockAsync(visit.Key, cancellationToken);
        await dbContext.LockDraftsAsync(visit, cancellationToken);
        var charge = await dbContext.VisitCharges.SingleAsync(c => c.Source == source && c.SourceId == sourceId, cancellationToken);
        if (charge.Status == VisitChargeStatus.Open) charge.Status = VisitChargeStatus.Removed;
        if (charge.Status != VisitChargeStatus.Billed) return;

        var invoice = await dbContext.Invoices.Include(i => i.LineItems).SingleAsync(i => i.Id == charge.InvoiceId, cancellationToken);
        if (invoice.Status != InvoiceStatus.Draft)
        {
            // Nothing is left for accounts to decide when a credit note took it off already.
            var share = FinanceRules.Shares(invoice.LineItems.Select(l => (l.Id, l.TotalPrice)), invoice.TotalAmount).GetValueOrDefault(charge.InvoiceLineItemId ?? Guid.Empty);
            var credited = await dbContext.CreditNoteLines
                .Where(l => l.InvoiceLineItemId == charge.InvoiceLineItemId && l.CreditNote.Status == CreditNoteStatus.Approved).SumAsync(l => l.Amount, cancellationToken);
            charge.Status = credited > 0 && credited >= share ? VisitChargeStatus.Removed : VisitChargeStatus.CancelledAfterIssue;
            return;
        }
        if (invoice.LineItems.FirstOrDefault(l => l.Id == charge.InvoiceLineItemId) is { } line)
        {
            dbContext.InvoiceLineItems.Remove(line);
            invoice.LineItems.Remove(line);
            BillingService.RecalculateTotals(invoice);
            invoice.UpdatedAtUtc = DateTime.UtcNow;
        }
        (charge.Status, charge.InvoiceLineItemId) = (VisitChargeStatus.Removed, null);
    }

    /// <summary>The visit is the appointment with all its encounters, or an encounter without an appointment.</summary>
    public sealed record Visit(Guid PatientId, Guid EncounterId, Guid? AppointmentId)
    {
        public string Key => $"billing:{AppointmentId ?? EncounterId}";
    }

    public static Task<Visit?> GetVisitAsync(HospitalDbContext dbContext, Guid encounterId, CancellationToken cancellationToken) =>
        dbContext.ClinicalEncounters.Where(e => e.Id == encounterId)
            .Select(e => new Visit(e.PatientId, e.Id, e.AppointmentId)).SingleOrDefaultAsync(cancellationToken);

    /// <summary>The active charge item an Admin chose, or null.</summary>
    public static Task<ChargeItem?> FindPriceAsync(this HospitalDbContext dbContext, VisitCharge charge, CancellationToken cancellationToken) =>
        dbContext.AutomaticPrices.AsNoTracking()
            .Where(p => p.Source == charge.Source && p.SourceKey == charge.PriceKey && p.ChargeItem.IsActive)
            .Select(p => p.ChargeItem).SingleOrDefaultAsync(cancellationToken);

    /// <summary>Adds the charge to the draft of the visit, or to a new one when there is none or it has been issued.</summary>
    public static async Task BillAsync(
        this HospitalDbContext dbContext, VisitCharge charge, ChargeItem price, Visit visit, Guid userId, CancellationToken cancellationToken)
    {
        await dbContext.LockDraftsAsync(visit, cancellationToken);
        var invoice = await dbContext.Invoices.Include(i => i.LineItems)
            .Where(i => i.Status == InvoiceStatus.Draft && i.EncounterId != null
                && (i.EncounterId == visit.EncounterId || (visit.AppointmentId != null && i.Encounter!.AppointmentId == visit.AppointmentId)))
            .OrderBy(i => i.CreatedAtUtc).FirstOrDefaultAsync(cancellationToken);
        if (invoice is null)
        {
            invoice = new Invoice
            {
                InvoiceNumber = BillingService.NewInvoiceNumber(),
                PatientId = visit.PatientId,
                EncounterId = visit.EncounterId,
                CreatedByUserId = userId
            };
            dbContext.Invoices.Add(invoice);
        }

        var line = new InvoiceLineItem
        {
            InvoiceId = invoice.Id,
            ChargeItemId = price.Id,
            Description = price.Description.Contains(charge.Description, StringComparison.OrdinalIgnoreCase)
                ? price.Description : $"{price.Description}: {charge.Description}",
            Quantity = charge.Quantity,
            UnitPrice = price.UnitPrice,
            TotalPrice = price.UnitPrice * charge.Quantity
        };
        if (line.Description.Length > 500) line.Description = line.Description[..500];
        dbContext.InvoiceLineItems.Add(line); // the change tracker puts it among the invoice's lines
        BillingService.RecalculateTotals(invoice);
        invoice.UpdatedAtUtc = DateTime.UtcNow;
        (charge.Status, charge.InvoiceId, charge.InvoiceLineItemId) = (VisitChargeStatus.Billed, invoice.Id, line.Id);
    }

    /// <summary>Changing an invoice together with its charges starts here, so that everyone locks in the same order.</summary>
    public static async Task LockInvoiceAsync(this HospitalDbContext dbContext, Guid invoiceId, CancellationToken cancellationToken)
    {
        if (dbContext.Database.IsRelational())
            await dbContext.Database.ExecuteSqlAsync($"""SELECT 1 FROM "Invoices" WHERE "Id" = {invoiceId} FOR UPDATE""", cancellationToken);
    }

    /// <summary>
    /// Waits for whoever is changing or issuing a draft of this visit, and keeps them waiting until this is saved.
    /// Without it, an accountant's click at the wrong moment could refuse a doctor's order.
    /// </summary>
    private static async Task LockDraftsAsync(this HospitalDbContext dbContext, Visit visit, CancellationToken cancellationToken)
    {
        if (!dbContext.Database.IsRelational()) return;
        await dbContext.Database.ExecuteSqlAsync($"""
            SELECT 1 FROM "Invoices" WHERE "Status" = 'Draft' AND "EncounterId" IN (
                SELECT "Id" FROM "ClinicalEncounters" WHERE "Id" = {visit.EncounterId} OR "AppointmentId" = {visit.AppointmentId})
            ORDER BY "Id" FOR UPDATE
            """, cancellationToken);
    }
}
