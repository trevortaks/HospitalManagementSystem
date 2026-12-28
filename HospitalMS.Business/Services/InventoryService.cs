using System.Linq.Expressions;
using HospitalMS.Business.Models;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public sealed class InventoryService(HospitalDbContext dbContext, HospitalClock clock) : IInventoryService
{
    // ── Categories ───────────────────────────────────────────────────────────

    public async Task<IReadOnlyList<InventoryCategoryResponse>> GetAllCategoriesAsync(bool? activeOnly = null, CancellationToken cancellationToken = default)
    {
        var query = dbContext.InventoryCategories.AsQueryable();
        if (activeOnly == true) query = query.Where(c => c.IsActive);
        return await query.OrderBy(c => c.Name).Select(ToCategoryResponse).ToArrayAsync(cancellationToken);
    }

    public async Task<InventoryCategoryResponse?> GetCategoryByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await dbContext.InventoryCategories.Where(c => c.Id == id).Select(ToCategoryResponse).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<InventoryCategoryResponse> CreateCategoryAsync(CreateInventoryCategoryRequest request, CancellationToken cancellationToken = default)
    {
        var cat = new InventoryCategory { Name = request.Name, Description = request.Description };
        dbContext.InventoryCategories.Add(cat);
        await dbContext.SaveChangesAsync(cancellationToken);
        return await LoadCategoryAsync(cat.Id, cancellationToken);
    }

    public async Task<InventoryCategoryResponse> ToggleCategoryActiveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var cat = await dbContext.InventoryCategories.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"Category '{id}' not found.");
        cat.IsActive = !cat.IsActive;
        await dbContext.SaveChangesAsync(cancellationToken);
        return await LoadCategoryAsync(id, cancellationToken);
    }

    // ── Items ────────────────────────────────────────────────────────────────

    public async Task<IReadOnlyList<InventoryItemResponse>> GetAllItemsAsync(Guid? categoryId = null, bool? lowStockOnly = null, CancellationToken cancellationToken = default)
    {
        var query = dbContext.InventoryItems.AsNoTracking()
            .Include(i => i.Category)
            .AsQueryable();
        if (categoryId.HasValue) query = query.Where(i => i.CategoryId == categoryId.Value);
        var items = await query.OrderBy(i => i.Name).ToListAsync(cancellationToken);
        var responses = items.Select(ToItemResponse).ToArray();
        if (lowStockOnly == true) responses = [.. responses.Where(r => r.IsLowStock)];
        return responses;
    }

    public async Task<PagedResult<InventoryItemResponse>> SearchItemsAsync(
        ListQuery list, Guid? categoryId = null, bool lowStockOnly = false, CancellationToken cancellationToken = default)
    {
        IQueryable<InventoryItem> query = dbContext.InventoryItems.AsNoTracking().Include(i => i.Category);
        if (categoryId is { } category) query = query.Where(x => x.CategoryId == category);
        if (lowStockOnly) query = query.Where(x => x.CurrentStock <= x.ReorderLevel);
        if (list.Status is ActiveState.Active or ActiveState.Inactive) query = query.Where(x => x.IsActive == (list.Status == ActiveState.Active));
        foreach (var word in Paging.Words(list.Text))
            query = query.Where(x => x.Name.ToLower().Contains(word) || x.Code.ToLower().Contains(word));

        var sorted = list.Sort switch
        {
            "code" => query.By(x => x.Code, list.Desc),
            "category" => query.By(x => x.Category.Name, list.Desc),
            "stock" => query.By(x => x.CurrentStock, list.Desc),
            "cost" => query.By(x => x.UnitCost, list.Desc),
            "status" => query.By(x => !x.IsActive, list.Desc),
            _ => query.By(x => x.Name, list.Desc)
        };
        return await sorted.ToPageAsync(list.Page, list.PageSize, ToItemResponse, cancellationToken);
    }

    public async Task<InventoryItemResponse?> GetItemByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await dbContext.InventoryItems.AsNoTracking()
            .Include(i => i.Category)
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
        return item is null ? null : ToItemResponse(item);
    }

    public async Task<InventoryItemResponse> CreateItemAsync(CreateInventoryItemRequest request, CancellationToken cancellationToken = default)
    {
        _ = await dbContext.InventoryCategories.FindAsync([request.CategoryId], cancellationToken)
            ?? throw new KeyNotFoundException($"Category '{request.CategoryId}' not found.");

        var item = new InventoryItem
        {
            CategoryId = request.CategoryId,
            Code = request.Code,
            Name = request.Name,
            Description = request.Description,
            Unit = request.Unit,
            ReorderLevel = request.ReorderLevel,
            UnitCost = request.UnitCost
        };
        dbContext.InventoryItems.Add(item);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToItemResponse(await LoadItemAsync(item.Id, cancellationToken));
    }

    public async Task<InventoryItemResponse> UpdateItemAsync(Guid id, UpdateInventoryItemRequest request, CancellationToken cancellationToken = default)
    {
        var item = await dbContext.InventoryItems.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"Item '{id}' not found.");
        item.Name = request.Name;
        item.Description = request.Description;
        item.Unit = request.Unit;
        item.ReorderLevel = request.ReorderLevel;
        item.UnitCost = request.UnitCost;
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToItemResponse(await LoadItemAsync(id, cancellationToken));
    }

    public async Task<InventoryItemResponse> ToggleItemActiveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await dbContext.InventoryItems.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"Item '{id}' not found.");
        item.IsActive = !item.IsActive;
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToItemResponse(await LoadItemAsync(id, cancellationToken));
    }

    // ── Stock Operations ─────────────────────────────────────────────────────

    public Task<PagedResult<StockTransactionResponse>> SearchTransactionsAsync(Guid itemId, ListQuery list, CancellationToken cancellationToken = default) =>
        dbContext.StockTransactions.AsNoTracking()
            .Include(t => t.Item)
            .Include(t => t.Batch)
            .Include(t => t.PerformedByUser)
            .Where(t => t.ItemId == itemId)
            .OrderByDescending(t => t.TransactedAtUtc)
            .ToPageAsync(list.Page, list.PageSize, ToTransactionResponse, cancellationToken);

    public async Task<IReadOnlyList<StockTransactionResponse>> GetTransactionsByItemAsync(Guid itemId, CancellationToken cancellationToken = default)
    {
        var txs = await dbContext.StockTransactions.AsNoTracking()
            .Include(t => t.Item)
            .Include(t => t.Batch)
            .Include(t => t.PerformedByUser)
            .Where(t => t.ItemId == itemId)
            .OrderByDescending(t => t.TransactedAtUtc)
            .ToListAsync(cancellationToken);
        return txs.Select(ToTransactionResponse).ToArray();
    }

    public async Task<StockTransactionResponse> StockInAsync(StockInRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Quantity <= 0) throw new ArgumentException("Quantity must be greater than zero.");
        return await ChangeAsync(request.ItemId, (item, ct) => dbContext.AddStockAsync(item, new StockTransaction
        {
            ItemId = item.Id,
            Type = StockTransactionType.In,
            Quantity = request.Quantity,
            ReferenceType = request.ReferenceType,
            ReferenceId = request.ReferenceId,
            Notes = request.Notes,
            PerformedByUserId = request.PerformedByUserId
        }, request.BatchNumber, request.ExpiryDate, ct), cancellationToken);
    }

    public async Task<StockTransactionResponse> StockOutAsync(StockOutRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Quantity <= 0) throw new ArgumentException("Quantity must be greater than zero.");
        return await ChangeAsync(request.ItemId, async (item, ct) =>
        {
            var (transactions, _) = await dbContext.TakeStockAsync(
                item, request.Quantity, request.BatchId, clock.Today, allowShort: false, () => new StockTransaction
                {
                    ItemId = item.Id,
                    Type = StockTransactionType.Out,
                    ReferenceType = request.ReferenceType,
                    ReferenceId = request.ReferenceId,
                    Notes = request.Notes,
                    PerformedByUserId = request.PerformedByUserId
                }, ct);
            return transactions[^1];
        }, cancellationToken);
    }

    public async Task<StockTransactionResponse> AdjustStockAsync(AdjustStockRequest request, CancellationToken cancellationToken = default)
    {
        if (request.NewQuantity < 0) throw new ArgumentException("Stock quantity cannot be negative.");
        return await ChangeAsync(request.ItemId, async (item, ct) =>
        {
            int delta;
            if (request.BatchId is { } batchId)
            {
                var batch = await dbContext.StockBatches.FirstOrDefaultAsync(b => b.Id == batchId && b.ItemId == item.Id, ct)
                    ?? throw new ArgumentException("Choose a batch of this item.");
                delta = request.NewQuantity - batch.Quantity;
                batch.Quantity = request.NewQuantity;
            }
            else
            {
                var inBatches = await dbContext.StockBatches.Where(b => b.ItemId == item.Id).SumAsync(b => b.Quantity, ct);
                if (request.NewQuantity < inBatches)
                    throw new InvalidOperationException($"The batches of this item add up to {inBatches}. Correct the batches first.");
                delta = request.NewQuantity - item.CurrentStock;
                await SettleShortagesAsync(item.Id, string.IsNullOrWhiteSpace(request.Notes) ? $"Stock counted: {request.NewQuantity}" : request.Notes, request.PerformedByUserId, ct);
            }

            item.CurrentStock += delta;
            var tx = new StockTransaction
            {
                ItemId = item.Id,
                BatchId = request.BatchId,
                Type = StockTransactionType.Adjustment,
                Quantity = delta,
                StockAfter = item.CurrentStock,
                Notes = request.Notes,
                PerformedByUserId = request.PerformedByUserId
            };
            dbContext.StockTransactions.Add(tx);
            return tx;
        }, cancellationToken);
    }

    /// <summary>One change to the stock of an item. Changes to the same item take turns, and it is saved with its history or not at all.</summary>
    private async Task<StockTransactionResponse> ChangeAsync(
        Guid itemId, Func<InventoryItem, CancellationToken, Task<StockTransaction>> change, CancellationToken cancellationToken)
    {
        var id = await dbContext.SaveWithRetryAsync(async ct =>
        {
            await using var transaction = await dbContext.BeginLockedAsync([StockLedger.Key(itemId)], ct);
            var item = await dbContext.InventoryItems.FindAsync([itemId], ct)
                ?? throw new KeyNotFoundException($"Item '{itemId}' not found.");
            var tx = await change(item, ct);
            await dbContext.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            return tx.Id;
        }, cancellationToken);
        return ToTransactionResponse(await LoadTransactionAsync(id, cancellationToken));
    }

    /// <summary>Counting an item makes its stock right again, whatever was missing before.</summary>
    private async Task SettleShortagesAsync(Guid itemId, string resolution, Guid userId, CancellationToken cancellationToken)
    {
        var open = await dbContext.StockShortages.Where(s => s.ItemId == itemId && s.ResolvedAtUtc == null).ToListAsync(cancellationToken);
        foreach (var shortage in open)
            (shortage.ResolvedAtUtc, shortage.ResolvedByUserId, shortage.Resolution) = (clock.UtcNow, userId, resolution);
    }

    // ── Batches and shortages ────────────────────────────────────────────────

    public async Task<StockLevel?> GetStockLevelAsync(Guid itemId, CancellationToken cancellationToken = default)
    {
        var item = await dbContext.InventoryItems.AsNoTracking().FirstOrDefaultAsync(i => i.Id == itemId, cancellationToken);
        return item is null ? null : await dbContext.GetStockLevelAsync(item, clock.Today, cancellationToken);
    }

    public async Task<IReadOnlyList<StockBatchResponse>> GetExpiringAsync(int days, CancellationToken cancellationToken = default)
    {
        var today = clock.Today;
        var until = today.AddDays(Math.Clamp(days, 0, 3650));
        return await dbContext.StockBatches.AsNoTracking()
            .Where(b => b.Quantity > 0 && b.ExpiryDate <= until)
            .OrderBy(b => b.ExpiryDate).ThenBy(b => b.Item.Name)
            .Take(MaxRows)
            .Select(b => new StockBatchResponse(
                b.Id, b.ItemId, b.Item.Code, b.Item.Name, b.Item.Unit, b.BatchNumber, b.ExpiryDate, b.Quantity, b.ExpiryDate < today))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StockShortageResponse>> GetShortagesAsync(bool resolved, CancellationToken cancellationToken = default)
    {
        var query = dbContext.StockShortages.AsNoTracking()
            .Include(s => s.Item).Include(s => s.CreatedByUser).Include(s => s.ResolvedByUser).AsQueryable();
        query = resolved
            ? query.Where(s => s.ResolvedAtUtc != null).OrderByDescending(s => s.ResolvedAtUtc)
            : query.Where(s => s.ResolvedAtUtc == null).OrderBy(s => s.CreatedAtUtc);
        return [.. (await query.Take(MaxRows).ToListAsync(cancellationToken)).Select(s => new StockShortageResponse(
            s.Id, s.ItemId, s.Item.Code, s.Item.Name, s.Item.Unit, s.Item.CurrentStock, s.Quantity, s.Reason,
            s.CreatedAtUtc, PersonName.Of(s.CreatedByUser), s.ResolvedAtUtc,
            s.ResolvedByUser is null ? null : PersonName.Of(s.ResolvedByUser), s.Resolution))];
    }

    public async Task ResolveShortageAsync(Guid id, ResolveShortageRequest request, Guid userId, CancellationToken cancellationToken = default)
    {
        var resolution = request.Resolution?.Trim();
        if (resolution?.Length > 500) throw new ArgumentException("The explanation is too long (500 characters at most).");
        if (string.IsNullOrEmpty(resolution)) throw new ArgumentException("Explain what was wrong or what was corrected.");

        var shortage = await dbContext.StockShortages.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"Shortage '{id}' not found.");
        if (shortage.ResolvedAtUtc is not null)
            throw new InvalidOperationException("Someone else has already settled this shortage.");

        if (request.CountedStock is { } counted)
        {
            // The count settles every open shortage of the item, this one included.
            await AdjustStockAsync(new AdjustStockRequest(shortage.ItemId, counted, userId, resolution), cancellationToken);
            return;
        }
        (shortage.ResolvedAtUtc, shortage.ResolvedByUserId, shortage.Resolution) = (clock.UtcNow, userId, resolution);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private const int MaxRows = 500;

    // ── Helpers ──────────────────────────────────────────────────────────────

    private Task<InventoryCategoryResponse> LoadCategoryAsync(Guid id, CancellationToken ct) =>
        dbContext.InventoryCategories.Where(c => c.Id == id).Select(ToCategoryResponse).FirstAsync(ct);

    private async Task<InventoryItem> LoadItemAsync(Guid id, CancellationToken ct) =>
        await dbContext.InventoryItems.AsNoTracking()
            .Include(i => i.Category)
            .FirstAsync(i => i.Id == id, ct);

    private async Task<StockTransaction> LoadTransactionAsync(Guid id, CancellationToken ct) =>
        await dbContext.StockTransactions.AsNoTracking()
            .Include(t => t.Item)
            .Include(t => t.Batch)
            .Include(t => t.PerformedByUser)
            .FirstAsync(t => t.Id == id, ct);

    // An expression, so that the database counts the items.
    private static readonly Expression<Func<InventoryCategory, InventoryCategoryResponse>> ToCategoryResponse = c =>
        new(c.Id, c.Name, c.Description, c.IsActive, c.CreatedAtUtc, c.Items.Count);

    private static InventoryItemResponse ToItemResponse(InventoryItem i) =>
        new(i.Id, i.CategoryId, i.Category.Name, i.Code, i.Name, i.Description,
            i.Unit, i.ReorderLevel, i.CurrentStock, i.UnitCost, i.IsActive, i.CreatedAtUtc,
            i.CurrentStock <= i.ReorderLevel);

    private static StockTransactionResponse ToTransactionResponse(StockTransaction t) =>
        new(t.Id, t.ItemId, t.Item.Code, t.Item.Name, t.Type, t.Quantity, t.StockAfter,
            t.ReferenceType, t.ReferenceId, t.Notes, t.PerformedByUser.Username, t.TransactedAtUtc, t.Batch?.BatchNumber);
}
