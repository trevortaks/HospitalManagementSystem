using HospitalMS.Business.Models;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>
/// The one place where stock goes in and out, so that an item, its batches and its history always agree. Nothing is
/// saved here. Call it while holding the item's <see cref="Key"/>, so that people who use the same item take turns.
/// </summary>
internal static class StockLedger
{
    public static string Key(Guid itemId) => $"stock:{itemId}";

    /// <summary>What can be handed out: the batches that have not expired, soonest to expire first, and the stock without a batch number.</summary>
    public static async Task<(IReadOnlyList<StockBatch> Batches, int Loose)> GetUsableAsync(
        this HospitalDbContext dbContext, InventoryItem item, DateOnly today, CancellationToken cancellationToken)
    {
        var batches = await dbContext.StockBatches.Where(b => b.ItemId == item.Id && b.Quantity > 0).ToListAsync(cancellationToken);
        return (
            [.. batches.Where(b => !b.IsExpired(today)).OrderBy(b => b.ExpiryDate ?? DateOnly.MaxValue).ThenBy(b => b.CreatedAtUtc)],
            Math.Max(0, item.CurrentStock - batches.Sum(b => b.Quantity)));
    }

    public static async Task<StockLevel> GetStockLevelAsync(
        this HospitalDbContext dbContext, InventoryItem item, DateOnly today, CancellationToken cancellationToken)
    {
        var batches = await dbContext.StockBatches.AsNoTracking().Where(b => b.ItemId == item.Id && b.Quantity > 0).ToListAsync(cancellationToken);
        var loose = Math.Max(0, item.CurrentStock - batches.Sum(b => b.Quantity));
        return new StockLevel(item.Id, item.Name, item.Unit, item.CurrentStock,
            loose + batches.Where(b => !b.IsExpired(today)).Sum(b => b.Quantity), loose,
            [.. batches.OrderBy(b => b.ExpiryDate ?? DateOnly.MaxValue).ThenBy(b => b.CreatedAtUtc).Select(b => new StockBatchResponse(
                b.Id, item.Id, item.Code, item.Name, item.Unit, b.BatchNumber, b.ExpiryDate, b.Quantity, b.IsExpired(today)))]);
    }

    /// <summary>Adds stock, to a batch when a number is given.</summary>
    public static async Task<StockTransaction> AddStockAsync(
        this HospitalDbContext dbContext, InventoryItem item, StockTransaction transaction, string? batchNumber, DateOnly? expiryDate,
        CancellationToken cancellationToken)
    {
        batchNumber = batchNumber?.Trim();
        if (string.IsNullOrEmpty(batchNumber))
        {
            if (expiryDate is not null) throw new ArgumentException("Enter the batch number that goes with the expiry date.");
        }
        else
        {
            if (batchNumber.Length > 64) throw new ArgumentException("The batch number is too long (64 characters at most).");
            if (expiryDate is { Year: < 2000 or > 2200 }) throw new ArgumentException("Enter a valid expiry date.");
            // Another line of the same delivery may have just added it.
            var batch = dbContext.StockBatches.Local.FirstOrDefault(b => b.ItemId == item.Id && b.BatchNumber == batchNumber)
                ?? await dbContext.StockBatches.FirstOrDefaultAsync(b => b.ItemId == item.Id && b.BatchNumber == batchNumber, cancellationToken);
            if (batch is null)
                dbContext.StockBatches.Add(batch = new StockBatch { ItemId = item.Id, BatchNumber = batchNumber, ExpiryDate = expiryDate });
            else if (expiryDate is not null && batch.ExpiryDate is not null && batch.ExpiryDate != expiryDate)
                throw new InvalidOperationException($"Batch {batch.BatchNumber} is already recorded with expiry date {batch.ExpiryDate:d MMM yyyy}. Check the date.");
            batch.ExpiryDate ??= expiryDate;
            batch.Quantity += transaction.Quantity;
            transaction.BatchId = batch.Id;
        }

        item.CurrentStock += transaction.Quantity;
        transaction.StockAfter = item.CurrentStock;
        dbContext.StockTransactions.Add(transaction);
        return transaction;
    }

    /// <summary>
    /// Takes stock out, with one line in the history for each batch it comes from.
    /// </summary>
    /// <param name="batchId">Null to use what expires first; <see cref="Guid.Empty"/> for the stock without a batch number.</param>
    /// <param name="allowShort">Also takes what the records do not have, which puts the item below its real stock until someone corrects it.</param>
    /// <returns>The history lines, and how much was not in the records.</returns>
    public static async Task<(IReadOnlyList<StockTransaction> Transactions, int Missing)> TakeStockAsync(
        this HospitalDbContext dbContext, InventoryItem item, int quantity, Guid? batchId, DateOnly today, bool allowShort,
        Func<StockTransaction> newTransaction, CancellationToken cancellationToken)
    {
        var (usable, loose) = await dbContext.GetUsableAsync(item, today, cancellationToken);
        var parts = new List<(StockBatch? Batch, int Quantity)>();
        var missing = 0;
        if (batchId is { } chosen && chosen != Guid.Empty)
        {
            var batch = await dbContext.StockBatches.FirstOrDefaultAsync(b => b.Id == chosen && b.ItemId == item.Id, cancellationToken)
                ?? throw new ArgumentException("Choose a batch of this item.");
            if (batch.Quantity < quantity)
                throw new InvalidOperationException($"Batch {batch.BatchNumber} has only {batch.Quantity} left. Choose \"first to expire\" to use several batches.");
            parts.Add((batch, quantity));
        }
        else
        {
            var left = quantity;
            if (batchId is null)
            {
                foreach (var batch in usable)
                {
                    if (left == 0) break;
                    var part = Math.Min(left, batch.Quantity);
                    parts.Add((batch, part));
                    left -= part;
                }
            }
            missing = Math.Max(0, left - loose);
            if (missing > 0 && !allowShort)
                throw new InvalidOperationException(batchId is null
                    ? $"Insufficient stock. Available: {quantity - missing}, requested: {quantity}."
                    : $"Only {loose} are in stock without a batch number.");
            if (left > 0) parts.Add((null, left));
        }

        var transactions = new List<StockTransaction>();
        foreach (var (batch, part) in parts)
        {
            if (batch is not null) batch.Quantity -= part;
            item.CurrentStock -= part;
            var transaction = newTransaction();
            (transaction.Quantity, transaction.StockAfter, transaction.BatchId) = (part, item.CurrentStock, batch?.Id);
            if (batch?.IsExpired(today) == true) transaction.Type = StockTransactionType.Waste;
            dbContext.StockTransactions.Add(transaction);
            transactions.Add(transaction);
        }
        return (transactions, missing);
    }
}
