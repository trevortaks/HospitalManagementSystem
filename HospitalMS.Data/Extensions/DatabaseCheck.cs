using HospitalMS.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalMS.Data.Extensions;

/// <param name="Schema">One of <see cref="DatabaseCheck"/>'s words.</param>
/// <param name="PendingMigrations">What this release would still apply.</param>
/// <param name="RecordTypes">How many kinds of records were read.</param>
public sealed record DatabaseCheckResult(string Schema, int PendingMigrations, int RecordTypes, string? UnreadableRecord = null)
{
    public bool IsUsable => Schema == DatabaseCheck.Current && UnreadableRecord is null;
}

/// <summary>
/// Can this release work with a database, for example one restored from a backup? It holds numbers and names of
/// record types only, never anything from a record. Used by deploy/backup/restore.sh.
/// </summary>
public static class DatabaseCheck
{
    public const string Current = "current";
    /// <summary>This release would still change the database when it starts.</summary>
    public const string Older = "older";
    /// <summary>A later release changed the database. This one must not run on it.</summary>
    public const string Newer = "newer";
    public const string NotHospitalMS = "not a HospitalMS database";

    /// <param name="migrate">Apply what is missing first, as a start of the API does. Only for a copy.</param>
    public static async Task<DatabaseCheckResult> CheckDatabaseAsync(this IServiceProvider services, bool migrate, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
        var applied = (await context.Database.GetAppliedMigrationsAsync(cancellationToken)).ToList();
        var known = context.Database.GetMigrations().ToList();
        var pending = known.Except(applied).Count();
        if (applied.Count == 0) return new(NotHospitalMS, pending, 0);
        if (applied.Except(known).Any()) return new(Newer, pending, 0);
        if (pending > 0)
        {
            if (!migrate) return new(Older, pending, 0);
            await services.InitializeHospitalDatabaseAsync(cancellationToken);
        }

        var read = typeof(DatabaseCheck).GetMethod(nameof(ReadOneAsync), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var count = 0;
        foreach (var type in context.Model.GetEntityTypes().Where(t => !t.IsOwned()).Select(t => t.ClrType).Distinct())
        {
            try
            {
                await (Task)read.MakeGenericMethod(type).Invoke(null, [context, cancellationToken])!;
                count++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return new(Current, pending, count, type.Name);
            }
        }
        return new(Current, pending, count);
    }

    private static Task ReadOneAsync<T>(HospitalDbContext context, CancellationToken cancellationToken) where T : class =>
        context.Set<T>().AsNoTracking().Take(1).ToListAsync(cancellationToken);
}
