namespace HospitalMS.Business.Models;

public sealed record CreatePrescriptionRequest(
    Guid EncounterId,
    Guid PatientId,
    Guid PrescribedByUserId,
    Guid MedicationId,
    string Dose,
    string Frequency,
    int? DurationDays = null,
    string? Instructions = null);

/// <param name="BatchId">Null for what expires first; an empty id for the stock without a batch number.</param>
/// <param name="ShortageReason">Required when more is dispensed than the records have.</param>
public sealed record DispensePrescriptionRequest(
    int QuantityDispensed,
    Guid DispensedByUserId,
    Guid? BatchId = null,
    string? ShortageReason = null);

/// <param name="Stock">Null when the medication is not linked to a stock item.</param>
public sealed record DispensingInfo(PrescriptionResponse Prescription, StockLevel? Stock);

public sealed record PrescriptionResponse(
    Guid Id,
    Guid EncounterId,
    Guid PatientId,
    string PatientName,
    string PatientMrn,
    Guid PrescribedByUserId,
    string PrescribedByName,
    Guid MedicationId,
    string MedicationGenericName,
    string? MedicationBrandName,
    string MedicationForm,
    string? Strength,
    string? RouteOfAdministration,
    string Dose,
    string Frequency,
    int? DurationDays,
    int? QuantityDispensed,
    string? Instructions,
    string Status,
    bool IsControlled,
    DateTime PrescribedAtUtc,
    DateTime? DispensedAtUtc,
    string? DispensedByName,
    DateTime? PatientDateOfBirth = null);
