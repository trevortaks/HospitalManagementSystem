namespace HospitalMS.Data.Persistence.Entities;

/// <summary>Takes an amount off an issued invoice. The invoice and its lines stay as they were issued.</summary>
public sealed class CreditNote
{
    /// <summary>Chosen by the form, so that sending it twice asks once.</summary>
    public Guid Id { get; set; }
    public uint Version { get; set; }
    public required string Number { get; set; }
    public Guid InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = null!;
    public required string Cause { get; set; }
    public required string Reason { get; set; }
    public decimal Amount { get; set; }
    public string Status { get; set; } = CreditNoteStatus.Requested;

    public DateTime RequestedAtUtc { get; set; }
    public Guid RequestedByUserId { get; set; }
    public User RequestedByUser { get; set; } = null!;
    public DateTime? DecidedAtUtc { get; set; }
    public Guid? DecidedByUserId { get; set; }
    public User? DecidedByUser { get; set; }
    public string? DecisionNote { get; set; }
    public long? ProfileId { get; set; }
    public HospitalProfile? Profile { get; set; }
    public ICollection<CreditNoteLine> Lines { get; set; } = [];
}

/// <summary>What is taken off one line of the invoice.</summary>
public sealed class CreditNoteLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CreditNoteId { get; set; }
    public CreditNote CreditNote { get; set; } = null!;
    public Guid InvoiceLineItemId { get; set; }
    public InvoiceLineItem InvoiceLineItem { get; set; } = null!;
    public decimal Amount { get; set; }
}

public static class CreditNoteStatus
{
    public const string Requested = "Requested";
    public const string Approved = "Approved";
    public const string Declined = "Declined";
    public const string Withdrawn = "Withdrawn";
    public static readonly string[] All = [Requested, Approved, Declined, Withdrawn];
}

public static class CreditCause
{
    public const string CancelledService = "CancelledService";
    public const string IncorrectCharge = "IncorrectCharge";
    public const string Adjustment = "Adjustment";
    public static readonly string[] All = [CancelledService, IncorrectCharge, Adjustment];
}
