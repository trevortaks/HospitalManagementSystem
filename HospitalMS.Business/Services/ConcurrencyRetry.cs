using HospitalMS.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>
/// Runs a read-check-write operation and, if another request changed the same row in between
/// (a <see cref="ConcurrentUpdateException"/>, which HospitalDbContext raises when a concurrency token no longer matches), re-runs it against
/// fresh data. The operation must load everything it changes itself, so a retry re-reads it.
/// </summary>
internal static class ConcurrencyRetry
{
    private const int MaxAttempts = 5;

    public static async Task<T> SaveWithRetryAsync<T>(
        this DbContext dbContext,
        Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await operation(cancellationToken);
            }
            catch (ConcurrentUpdateException) when (attempt < MaxAttempts)
            {
                // Forget the stale entities (and the rows this attempt added) and start over.
                dbContext.ChangeTracker.Clear();
                await Task.Delay(Random.Shared.Next(5, 25 * attempt), cancellationToken);
            }
            catch (ConcurrentUpdateException)
            {
                dbContext.ChangeTracker.Clear();
                throw;
            }
        }
    }
}
