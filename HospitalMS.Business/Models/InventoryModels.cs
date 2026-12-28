namespace HospitalMS.Business.Models;

public record InventoryCategoryResponse(
    Guid Id,
    string Name,
    string? Description,
    bool IsActive,
    DateTime CreatedAtUtc,
    int ItemCount);

public record CreateInventoryCategoryRequest(
    string Name,
    string? Description = null);

public record InventoryItemResponse(
    Guid Id,
    Guid CategoryId,
    string CategoryName,
    string Code,
    string Name,
    string? Description,
    string Unit,
    int ReorderLevel,
    int CurrentStock,
    decimal UnitCost,
    bool IsActive,
    DateTime CreatedAtUtc,
    bool IsLowStock);

public record CreateInventoryItemRequest(
    Guid CategoryId,
    string Code,
    string Name,
    string Unit,
    int ReorderLevel,
    decimal UnitCost,
    string? Description = null);

public record UpdateInventoryItemRequest(
    string Name,
    string Unit,
    int ReorderLevel,
    decimal UnitCost,
    string? Description = null);

public record StockTransactionResponse(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string Type,
    int Quantity,
    int StockAfter,
    string? ReferenceType,
    Guid? ReferenceId,
    string? Notes,
    string PerformedByUsername,
    DateTime TransactedAtUtc,
    string? BatchNumber = null);

public record StockInRequest(
    Guid ItemId,
    int Quantity,
    Guid PerformedByUserId,
    string? Notes = null,
    string? ReferenceType = null,
    Guid? ReferenceId = null,
    string? BatchNumber = null,
    DateOnly? ExpiryDate = null);

/// <param name="BatchId">Null for what expires first; an empty id for the stock without a batch number.</param>
public record StockOutRequest(
    Guid ItemId,
    int Quantity,
    Guid PerformedByUserId,
    string? Notes = null,
    string? ReferenceType = null,
    Guid? ReferenceId = null,
    Guid? BatchId = null);

/// <param name="BatchId">When given, <paramref name="NewQuantity"/> is the count of this batch and not of the whole item.</param>
public record AdjustStockRequest(
    Guid ItemId,
    int NewQuantity,
    Guid PerformedByUserId,
    string? Notes = null,
    Guid? BatchId = null);

public sealed record StockBatchResponse(
    Guid Id, Guid ItemId, string ItemCode, string ItemName, string Unit,
    string BatchNumber, DateOnly? ExpiryDate, int Quantity, bool IsExpired);

/// <param name="Loose">Stock without a batch number.</param>
/// <param name="Available">What can be handed out: without the expired batches.</param>
public sealed record StockLevel(
    Guid ItemId, string ItemName, string Unit, int CurrentStock, int Available, int Loose, IReadOnlyList<StockBatchResponse> Batches);

/// <summary>More was dispensed than the records had.</summary>
public sealed record StockShortageResponse(
    Guid Id, Guid ItemId, string ItemCode, string ItemName, string Unit, int CurrentStock, int Quantity, string Reason,
    DateTime CreatedAtUtc, string CreatedByName, DateTime? ResolvedAtUtc, string? ResolvedByName, string? Resolution);

/// <param name="CountedStock">What was counted on the shelf, when the stock was counted.</param>
public sealed record ResolveShortageRequest(string? Resolution, int? CountedStock = null);
