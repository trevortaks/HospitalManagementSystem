namespace HospitalMS.Data.Persistence.Entities;

/// <summary>
/// The request to give a payment back or to undo one that was recorded by mistake, and what became of it. The payment itself
/// is never changed: only an approved request counts, through a <see cref="PaymentAdjustment"/>.
/// </summary>
public sealed class Refund
{
    /// <summary>Chosen by the form, so that sending it twice asks once.</summary>
    public Guid Id { get; set; }
    public uint Version { get; set; }
    public required string Number { get; set; }
    public string Kind { get; set; } = RefundKind.Refund;
    public Guid InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = null!;
    public Guid PaymentId { get; set; }
    public Payment Payment { get; set; } = null!;
    public decimal Amount { get; set; }
    /// <summary>What goes back in the currency of the payment, at the payment's rate. Null when it was made in the hospital's currency.</summary>
    public decimal? CurrencyAmount { get; set; }
    public required string Reason { get; set; }
    public string Status { get; set; } = RefundStatus.Requested;

    public DateTime RequestedAtUtc { get; set; }
    public Guid RequestedByUserId { get; set; }
    public User RequestedByUser { get; set; } = null!;

    /// <summary>Approved, declined or withdrawn.</summary>
    public DateTime? DecidedAtUtc { get; set; }
    public Guid? DecidedByUserId { get; set; }
    public User? DecidedByUser { get; set; }
    public string? DecisionNote { get; set; }

    /// <summary>When someone confirmed that the money went back, or that it could not. Approving alone does not say so.</summary>
    public DateTime? ClosedAtUtc { get; set; }
    public Guid? ClosedByUserId { get; set; }
    public User? ClosedByUser { get; set; }
    public string? ReturnMethod { get; set; }
    public string? ReturnReference { get; set; }
    public string? CloseNote { get; set; }

    /// <summary>The shift whose cash went back.</summary>
    public Guid? ShiftId { get; set; }
    public CashierShift? Shift { get; set; }

    /// <summary>The hospital's details on the refund receipt, from the approval.</summary>
    public long? ProfileId { get; set; }
    public HospitalProfile? Profile { get; set; }
}

public static class RefundKind
{
    /// <summary>The hospital had the money and gives it back.</summary>
    public const string Refund = "Refund";
    /// <summary>The payment was recorded by mistake or did not arrive. No money goes back.</summary>
    public const string Reversal = "Reversal";
    public static readonly string[] All = [Refund, Reversal];
}

public static class RefundStatus
{
    public const string Requested = "Requested";
    /// <summary>The balance of the invoice is changed. For a refund, the money still has to go back.</summary>
    public const string Approved = "Approved";
    public const string Returned = "Returned";
    public const string Declined = "Declined";
    public const string Withdrawn = "Withdrawn";
    /// <summary>Approved, but the money could not be given back, so the payment counts again.</summary>
    public const string Failed = "Failed";
    public static readonly string[] All = [Requested, Approved, Returned, Declined, Withdrawn, Failed];
}

/// <summary>
/// What changed about a payment after it was recorded. Rows are only ever added; the database refuses to change or delete
/// them. What an invoice has been paid is its payments plus these amounts.
/// </summary>
public sealed class PaymentAdjustment
{
    public long Id { get; set; }
    public Guid PaymentId { get; set; }
    public Payment Payment { get; set; } = null!;
    public Guid InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = null!;
    public Guid RefundId { get; set; }
    public Refund Refund { get; set; } = null!;
    public required string Kind { get; set; }

    /// <summary>Negative for a refund or reversal; positive when a refund failed.</summary>
    public decimal Amount { get; set; }

    /// <summary>The open shift from which a reversed cash payment was taken out. Null when that shift had been closed.</summary>
    public Guid? ShiftId { get; set; }
    public CashierShift? Shift { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid CreatedByUserId { get; set; }
    public User CreatedByUser { get; set; } = null!;
}

public static class AdjustmentKind
{
    public const string Refund = "Refund";
    public const string Reversal = "Reversal";
    public const string RefundFailed = "RefundFailed";
}
