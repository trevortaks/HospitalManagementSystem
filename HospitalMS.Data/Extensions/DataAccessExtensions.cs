using HospitalMS.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HospitalMS.Data.Extensions;

public static class DataAccessExtensions
{
    /// <summary>The first (baseline) migration; every later schema change is a migration after it.</summary>
    public const string BaselineMigration = "ConsolidatedSchema";

    // Arbitrary key for the PostgreSQL advisory lock that keeps two instances starting at the same
    // time from upgrading a legacy database concurrently.
    private const long LegacyUpgradeLockKey = 0x48_4D_53_4C_45_47; // "HMSLEG"

    /// <summary>
    /// Brings the database schema up to date with EF Core migrations, the single source of the
    /// schema. A database created before the migrations were consolidated is first upgraded and
    /// marked as being at the baseline (see <see cref="LegacySchema"/>).
    /// </summary>
    public static async Task InitializeHospitalDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);

        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger(nameof(DataAccessExtensions));

        // The in-memory provider (no connection string configured) has no schema to create.
        if (!context.Database.IsRelational())
        {
            logger.LogInformation("Non-relational database provider; skipping schema initialization.");
            return;
        }

        await AdoptLegacyDatabaseAsync(context, logger, cancellationToken);

        var pending = (await context.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
        if (pending.Count > 0)
        {
            logger.LogInformation("Applying {Count} migration(s): {Migrations}", pending.Count, string.Join(", ", pending));
        }

        await context.Database.MigrateAsync(cancellationToken);
        logger.LogInformation("Database schema is up to date.");
    }

    private static async Task AdoptLegacyDatabaseAsync(HospitalDbContext context, ILogger logger, CancellationToken cancellationToken)
    {
        var baseline = context.Database.GetMigrations()
            .Single(id => id.EndsWith("_" + BaselineMigration, StringComparison.Ordinal));

        await context.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await context.Database.ExecuteSqlRawAsync($"SELECT pg_advisory_lock({LegacyUpgradeLockKey})", cancellationToken);
            try
            {
                var hasTables = await context.Database
                    .SqlQueryRaw<bool>("""SELECT to_regclass('public."Patients"') IS NOT NULL AS "Value" """)
                    .SingleAsync(cancellationToken);
                if (!hasTables)
                    return; // a new database: the migrations create everything

                var applied = await context.Database.GetAppliedMigrationsAsync(cancellationToken);
                if (applied.Contains(baseline))
                    return; // already managed by migrations

                logger.LogWarning("Database predates the consolidated migrations; upgrading it to the baseline schema.");
                foreach (var sql in LegacySchema.Statements.Concat(LegacySchema.CatchUp))
                    await context.Database.ExecuteSqlRawAsync(sql, cancellationToken);

                await context.Database.ExecuteSqlRawAsync(
                    """
                    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
                    VALUES ({0}, {1})
                    ON CONFLICT ("MigrationId") DO NOTHING
                    """,
                    [baseline, ProductInfo.GetVersion()],
                    cancellationToken);
                logger.LogWarning("Marked migration {Migration} as applied.", baseline);
            }
            finally
            {
                await context.Database.ExecuteSqlRawAsync($"SELECT pg_advisory_unlock({LegacyUpgradeLockKey})", CancellationToken.None);
            }
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }
}
