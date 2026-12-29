using HospitalMS.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace HospitalMS.Business.Services;

internal static class AdvisoryLocks
{
    /// <summary>
    /// Starts a transaction and waits for its turn on each key. The locks end with the transaction. Keys are
    /// always taken in the same order, so two requests cannot wait for each other. Null on a database without
    /// transactions, which only the tests use.
    /// </summary>
    public static async Task<IDbContextTransaction?> BeginLockedAsync(
        this HospitalDbContext dbContext, IEnumerable<string> keys, CancellationToken cancellationToken)
    {
        if (!dbContext.Database.IsRelational()) return null;

        var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            foreach (var key in keys.Distinct().Order(StringComparer.Ordinal))
                await dbContext.LockAsync(key, cancellationToken);
            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    /// <summary>As <see cref="LockAsync"/>, but holders of this one only keep out who wants the lock alone.</summary>
    public static async Task LockSharedAsync(this HospitalDbContext dbContext, string key, CancellationToken cancellationToken)
    {
        if (dbContext.Database.IsRelational())
            await dbContext.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock_shared(hashtextextended({key}, 0))", cancellationToken);
    }

    /// <summary>One more lock in the running transaction.</summary>
    public static async Task LockAsync(this HospitalDbContext dbContext, string key, CancellationToken cancellationToken)
    {
        if (dbContext.Database.IsRelational())
            await dbContext.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
    }
}
