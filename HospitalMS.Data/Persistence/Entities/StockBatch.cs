namespace HospitalMS.Data.Persistence.Entities;

/// <summary>
/// What is left of one delivery of an item. Stock from before batches were recorded has none: it is the
/// item's <see cref="InventoryItem.CurrentStock"/> less all its batches.
/// </summary>
public sealed class StockBatch
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public uint Version { get; set; }
    public Guid ItemId { get; set; }
    public InventoryItem Item { get; set; } = null!;
    public required string BatchNumber { get; set; }
    /// <summary>The last day it may be used.</summary>
    public DateOnly? ExpiryDate { get; set; }
    public int Quantity { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public bool IsExpired(DateOnly today) => ExpiryDate < today;
}

/// <summary>More was dispensed than the records had. Someone has to find out why and correct the stock.</summary>
public sealed class StockShortage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public uint Version { get; set; }
    public Guid ItemId { get; set; }
    public InventoryItem Item { get; set; } = null!;
    public Guid PrescriptionId { get; set; }
    public Prescription Prescription { get; set; } = null!;
    public int Quantity { get; set; }
    public required string Reason { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public Guid CreatedByUserId { get; set; }
    public User CreatedByUser { get; set; } = null!;
    public DateTime? ResolvedAtUtc { get; set; }
    public Guid? ResolvedByUserId { get; set; }
    public User? ResolvedByUser { get; set; }
    public string? Resolution { get; set; }
}
