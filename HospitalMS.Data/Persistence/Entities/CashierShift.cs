namespace HospitalMS.Data.Persistence.Entities;

/// <summary>What one person takes and gives back between opening and counting a cash drawer.</summary>
public sealed class CashierShift
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public uint Version { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public string Status { get; set; } = ShiftStatus.Open;
    public DateTime OpenedAtUtc { get; set; }
    public decimal OpeningCash { get; set; }

    public DateTime? ClosedAtUtc { get; set; }
    /// <summary>What should have been in the drawer when it was closed. Kept, so that the report says the same for ever.</summary>
    public decimal? ExpectedCash { get; set; }
    public decimal? CountedCash { get; set; }
    public string? VarianceExplanation { get; set; }

    public DateTime? ReviewedAtUtc { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public User? ReviewedByUser { get; set; }
    public string? ReviewNote { get; set; }
}

public static class ShiftStatus
{
    public const string Open = "Open";
    public const string Closed = "Closed";
    public const string Reviewed = "Reviewed";
    public static readonly string[] All = [Open, Closed, Reviewed];
}
