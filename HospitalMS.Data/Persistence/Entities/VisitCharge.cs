namespace HospitalMS.Data.Persistence.Entities;

/// <summary>What is charged automatically.</summary>
public static class ChargeSource
{
    /// <summary>Priced by encounter type.</summary>
    public const string Consultation = "Consultation";
    /// <summary>Priced by lab panel.</summary>
    public const string Lab = "Lab";
    /// <summary>Priced by modality.</summary>
    public const string Imaging = "Imaging";
    /// <summary>Priced by medication, for each unit dispensed.</summary>
    public const string Medication = "Medication";
    /// <summary>Priced by ward type, for each night of a stay.</summary>
    public const string Accommodation = "Accommodation";
    public static readonly string[] All = [Consultation, Lab, Imaging, Medication, Accommodation];
}

/// <summary>Which charge item an Admin chose for one kind of care. Without any price for a source, nothing of it is charged.</summary>
public sealed class AutomaticPrice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Source { get; set; }
    /// <summary>The encounter type, the modality, the ward type, or the id of the panel or medication.</summary>
    public required string SourceKey { get; set; }
    public Guid ChargeItemId { get; set; }
    public ChargeItem ChargeItem { get; set; } = null!;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public static class VisitChargeStatus
{
    /// <summary>On an invoice.</summary>
    public const string Billed = "Billed";
    /// <summary>Not on an invoice: there was no price, or the invoice was voided. Accounts decide.</summary>
    public const string Open = "Open";
    /// <summary>The order was cancelled when the invoice had already been issued. Accounts decide.</summary>
    public const string CancelledAfterIssue = "CancelledAfterIssue";
    /// <summary>The order was cancelled, or accounts decided not to charge it.</summary>
    public const string Removed = "Removed";
}

/// <summary>
/// One thing that was done and its charge. The database allows one row for each source and id, so a consultation,
/// order or prescription can never be charged twice, whatever happens to the invoice.
/// </summary>
public sealed class VisitCharge
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public uint Version { get; set; }
    public required string Source { get; set; }
    /// <summary>The appointment (or an encounter without one), lab order, imaging request or prescription. Nights are counted for the stay, so each of their rows has an id of its own.</summary>
    public Guid SourceId { get; set; }
    public required string PriceKey { get; set; }
    public Guid EncounterId { get; set; }
    public ClinicalEncounter Encounter { get; set; } = null!;
    public Guid PatientId { get; set; }
    public Patient Patient { get; set; } = null!;
    public required string Description { get; set; }
    public int Quantity { get; set; } = 1;
    public string Status { get; set; } = VisitChargeStatus.Open;
    public Guid? InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }
    public Guid? InvoiceLineItemId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public Guid CreatedByUserId { get; set; }
}
