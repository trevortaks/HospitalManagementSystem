using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public sealed class PrescriptionService(HospitalDbContext dbContext, HospitalClock clock) : IPrescriptionService
{
    public async Task<IReadOnlyList<PrescriptionResponse>> GetAllAsync(
        Guid? patientId = null,
        Guid? encounterId = null,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = Detailed();

        if (patientId.HasValue)
            query = query.Where(p => p.PatientId == patientId.Value);
        if (encounterId.HasValue)
            query = query.Where(p => p.EncounterId == encounterId.Value);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(p => p.Status == status);

        var prescriptions = await query
            .OrderByDescending(p => p.PrescribedAtUtc)
            .ToListAsync(cancellationToken);

        return prescriptions.Select(ToResponse).ToArray();
    }

    private IQueryable<Prescription> Detailed() => dbContext.Prescriptions.AsNoTracking()
            .Include(p => p.Patient)
            .Include(p => p.Medication)
            .Include(p => p.PrescribedByUser)
            .Include(p => p.DispensedByUser);

    public async Task<PagedResult<PrescriptionResponse>> SearchAsync(ListQuery list, CancellationToken cancellationToken = default)
    {
        var query = Detailed();
        if (list.PatientId is { } patientId) query = query.Where(x => x.PatientId == patientId);
        if (list.EncounterId is { } encounterId) query = query.Where(x => x.EncounterId == encounterId);
        if (!string.IsNullOrWhiteSpace(list.Status)) query = query.Where(x => x.Status == list.Status);
        foreach (var word in Paging.Words(list.Text))
            query = query.Where(x =>
                x.Patient.FirstName.ToLower().Contains(word) || x.Patient.LastName.ToLower().Contains(word)
                || x.Patient.MedicalRecordNumber.ToLower().Contains(word)
                || x.Medication.GenericName.ToLower().Contains(word)
                || (x.Medication.BrandName != null && x.Medication.BrandName.ToLower().Contains(word)));

        var sorted = list.Sort switch
        {
            "patient" => query.By(x => x.Patient.LastName, list.Desc).Then(x => x.Patient.FirstName, list.Desc),
            "medication" => query.By(x => x.Medication.GenericName, list.Desc),
            "doctor" => query.By(x => x.PrescribedByUser.LastName, list.Desc).Then(x => x.PrescribedByUser.FirstName, list.Desc),
            "status" => query.By(x => x.Status, list.Desc),
            "date" => query.By(x => x.PrescribedAtUtc, list.Desc),
            _ => query.OrderByDescending(x => x.PrescribedAtUtc)
        };
        return await sorted.ToPageAsync(list.Page, list.PageSize, ToResponse, cancellationToken);
    }

    public async Task<PrescriptionResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var prescription = await dbContext.Prescriptions
            .AsNoTracking()
            .Include(p => p.Patient)
            .Include(p => p.Medication)
            .Include(p => p.PrescribedByUser)
            .Include(p => p.DispensedByUser)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        return prescription is null ? null : ToResponse(prescription);
    }

    public async Task<PrescriptionResponse> CreateAsync(CreatePrescriptionRequest request, CancellationToken cancellationToken = default)
    {
        var prescription = new Prescription
        {
            EncounterId = request.EncounterId,
            PatientId = request.PatientId,
            PrescribedByUserId = request.PrescribedByUserId,
            MedicationId = request.MedicationId,
            Dose = request.Dose,
            Frequency = request.Frequency,
            DurationDays = request.DurationDays,
            Instructions = request.Instructions,
            Status = PrescriptionStatus.Active
        };

        dbContext.Prescriptions.Add(prescription);
        await dbContext.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(prescription.Id, cancellationToken)
            ?? throw new InvalidOperationException("Prescription not found after creation.");
    }

    public async Task<DispensingInfo?> GetDispensingAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (await GetByIdAsync(id, cancellationToken) is not { } prescription) return null;
        var item = await dbContext.Medications.AsNoTracking()
            .Where(m => m.Id == prescription.MedicationId).Select(m => m.InventoryItem).SingleOrDefaultAsync(cancellationToken);
        return new DispensingInfo(prescription, item is null ? null : await dbContext.GetStockLevelAsync(item, clock.Today, cancellationToken));
    }

    public async Task<PrescriptionResponse> DispenseAsync(Guid id, DispensePrescriptionRequest request, CancellationToken cancellationToken = default)
    {
        if (request.QuantityDispensed <= 0) throw new ArgumentException("Enter how much is dispensed.");
        var reason = request.ShortageReason?.Trim();
        if (reason?.Length > 500) throw new ArgumentException("The reason is too long (500 characters at most).");

        var itemId = await dbContext.Prescriptions.Where(p => p.Id == id).Select(p => p.Medication.InventoryItemId).SingleOrDefaultAsync(cancellationToken);
        // The order, the stock, the shortage and the charge are saved together or not at all. A second click waits here and
        // then finds the prescription dispensed.
        var keys = new List<string> { $"prescription:{id}" };
        if (itemId is { } linked) keys.Add(StockLedger.Key(linked));
        await dbContext.SaveWithRetryAsync(async ct =>
        {
            await using var transaction = await dbContext.BeginLockedAsync(keys, ct);
            var prescription = await dbContext.Prescriptions.FindAsync([id], ct)
                ?? throw new KeyNotFoundException($"Prescription '{id}' was not found.");
            if (prescription.Status != PrescriptionStatus.Active)
                throw new InvalidOperationException($"Cannot dispense a prescription with status '{prescription.Status}'.");

            prescription.Status = PrescriptionStatus.Dispensed;
            prescription.QuantityDispensed = request.QuantityDispensed;
            prescription.DispensedByUserId = request.DispensedByUserId;
            prescription.DispensedAtUtc = clock.UtcNow;
            if (itemId is not null) await TakeFromStockAsync(prescription, itemId.Value, request, reason, ct);

            var medication = await dbContext.Medications.Where(m => m.Id == prescription.MedicationId)
                .Select(m => new { m.GenericName, m.Strength }).SingleAsync(ct);
            await dbContext.ChargeAsync(ChargeSource.Medication, id, prescription.MedicationId.ToString(), prescription.EncounterId,
                $"{medication.GenericName} {medication.Strength}".Trim(), request.QuantityDispensed, request.DispensedByUserId, ct);

            await dbContext.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            return true;
        }, cancellationToken);

        return await GetByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException("Prescription not found after dispense.");
    }

    private async Task TakeFromStockAsync(
        Prescription prescription, Guid itemId, DispensePrescriptionRequest request, string? reason, CancellationToken cancellationToken)
    {
        var item = await dbContext.InventoryItems.FindAsync([itemId], cancellationToken)
            ?? throw new KeyNotFoundException($"Item '{itemId}' not found.");
        if (request.BatchId is { } batchId
            && (await dbContext.StockBatches.FindAsync([batchId], cancellationToken))?.IsExpired(clock.Today) == true)
            throw new InvalidOperationException("That batch has expired. Choose another one.");

        var (_, missing) = await dbContext.TakeStockAsync(
            item, request.QuantityDispensed, request.BatchId, clock.Today, allowShort: request.BatchId is null,
            () => new StockTransaction
            {
                ItemId = itemId,
                Type = StockTransactionType.Out,
                ReferenceType = nameof(Prescription),
                ReferenceId = prescription.Id,
                PerformedByUserId = request.DispensedByUserId,
                TransactedAtUtc = clock.UtcNow
            }, cancellationToken);
        if (missing == 0) return;

        if (string.IsNullOrEmpty(reason))
            throw new InvalidOperationException(
                $"The records show {request.QuantityDispensed - missing} {item.Unit} of {item.Name} in stock, {missing} too few. Enter a reason to dispense anyway.");
        dbContext.StockShortages.Add(new StockShortage
        {
            ItemId = itemId,
            PrescriptionId = prescription.Id,
            Quantity = missing,
            Reason = reason,
            CreatedByUserId = request.DispensedByUserId,
            CreatedAtUtc = clock.UtcNow
        });
        await dbContext.NotifyRoleAsync(NotificationKind.StockShortage, $"{NotificationKind.StockShortage}:{prescription.Id:N}", UserRoles.Pharmacist, request.DispensedByUserId, clock.UtcNow, cancellationToken, itemId);
    }

    public async Task<PrescriptionResponse> CancelAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var prescription = await dbContext.Prescriptions.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"Prescription '{id}' was not found.");

        if (prescription.Status == PrescriptionStatus.Dispensed)
            throw new InvalidOperationException("Cannot cancel a prescription that has already been dispensed.");

        prescription.Status = PrescriptionStatus.Cancelled;
        await dbContext.EndSchedulesAsync(dbContext.Prescriptions.Where(p => p.Id == id), clock.UtcNow, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(id, cancellationToken)
            ?? throw new InvalidOperationException("Prescription not found after cancel.");
    }

    private static PrescriptionResponse ToResponse(Prescription p) => new(
        p.Id,
        p.EncounterId,
        p.PatientId,
        $"{p.Patient.FirstName} {p.Patient.LastName}",
        p.Patient.MedicalRecordNumber,
        p.PrescribedByUserId,
        PersonName.Of(p.PrescribedByUser),
        p.MedicationId,
        p.Medication.GenericName,
        p.Medication.BrandName,
        p.Medication.Form,
        p.Medication.Strength,
        p.Medication.RouteOfAdministration,
        p.Dose,
        p.Frequency,
        p.DurationDays,
        p.QuantityDispensed,
        p.Instructions,
        p.Status,
        p.Medication.IsControlled,
        p.PrescribedAtUtc,
        p.DispensedAtUtc,
        p.DispensedByUser is null ? null : PersonName.Of(p.DispensedByUser),
        p.Patient.DateOfBirth);
}
