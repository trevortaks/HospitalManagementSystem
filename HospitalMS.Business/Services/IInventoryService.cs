using HospitalMS.Business.Models;

namespace HospitalMS.Business.Services;

public interface IInventoryService
{
    Task<PagedResult<InventoryItemResponse>> SearchItemsAsync(ListQuery list, Guid? categoryId = null, bool lowStockOnly = false, CancellationToken cancellationToken = default);
    /// <summary>What went in and out of an item, the latest first.</summary>
    Task<PagedResult<StockTransactionResponse>> SearchTransactionsAsync(Guid itemId, ListQuery list, CancellationToken cancellationToken = default);
    // Categories
    Task<IReadOnlyList<InventoryCategoryResponse>> GetAllCategoriesAsync(bool? activeOnly = null, CancellationToken cancellationToken = default);
    Task<InventoryCategoryResponse?> GetCategoryByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<InventoryCategoryResponse> CreateCategoryAsync(CreateInventoryCategoryRequest request, CancellationToken cancellationToken = default);
    Task<InventoryCategoryResponse> ToggleCategoryActiveAsync(Guid id, CancellationToken cancellationToken = default);

    // Items
    Task<IReadOnlyList<InventoryItemResponse>> GetAllItemsAsync(Guid? categoryId = null, bool? lowStockOnly = null, CancellationToken cancellationToken = default);
    Task<InventoryItemResponse?> GetItemByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<InventoryItemResponse> CreateItemAsync(CreateInventoryItemRequest request, CancellationToken cancellationToken = default);
    Task<InventoryItemResponse> UpdateItemAsync(Guid id, UpdateInventoryItemRequest request, CancellationToken cancellationToken = default);
    Task<InventoryItemResponse> ToggleItemActiveAsync(Guid id, CancellationToken cancellationToken = default);

    // Stock operations
    Task<IReadOnlyList<StockTransactionResponse>> GetTransactionsByItemAsync(Guid itemId, CancellationToken cancellationToken = default);
    Task<StockTransactionResponse> StockInAsync(StockInRequest request, CancellationToken cancellationToken = default);
    Task<StockTransactionResponse> StockOutAsync(StockOutRequest request, CancellationToken cancellationToken = default);
    Task<StockTransactionResponse> AdjustStockAsync(AdjustStockRequest request, CancellationToken cancellationToken = default);

    // Batches and shortages
    Task<StockLevel?> GetStockLevelAsync(Guid itemId, CancellationToken cancellationToken = default);
    /// <summary>Batches with stock left that have expired or will within so many days.</summary>
    Task<IReadOnlyList<StockBatchResponse>> GetExpiringAsync(int days, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StockShortageResponse>> GetShortagesAsync(bool resolved, CancellationToken cancellationToken = default);
    Task ResolveShortageAsync(Guid id, ResolveShortageRequest request, Guid userId, CancellationToken cancellationToken = default);
}
