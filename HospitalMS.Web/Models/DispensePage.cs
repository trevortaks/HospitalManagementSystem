using HospitalMS.Business.Models;

namespace HospitalMS.Web.Models;

/// <summary>The dispensing form. After a refusal it keeps what was entered and says why.</summary>
public sealed record DispensePage(DispensingInfo Info, int? Quantity = null, Guid? BatchId = null, string? ShortageReason = null, string? Error = null);

public sealed record MedicationStockPage(MedicationResponse Medication, IReadOnlyList<InventoryItemResponse> Items);

public sealed record StockChecksPage(IReadOnlyList<StockShortageResponse> Shortages, IReadOnlyList<StockBatchResponse> Expiring, int Days, bool Resolved);
