using System.Data;
using HospitalMS.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HospitalMS.Data.Extensions;

public static class DataAccessExtensions
{
    public static async Task InitializeHospitalDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);

        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger(nameof(DataAccessExtensions));

        logger.LogInformation("Initializing database schema...");

        // The API and the web app start together, and "IF NOT EXISTS" does not protect two sessions that create
        // the same table at the same moment. So one waits for the other.
        await context.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var timeout = context.Database.GetCommandTimeout();
            context.Database.SetCommandTimeout(TimeSpan.FromMinutes(5));
            await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_lock({SchemaLock})", cancellationToken);
            await context.Database.MigrateAsync(cancellationToken);
            context.Database.SetCommandTimeout(timeout);

            foreach (var sql in LateIndexes.All)
                await context.Database.ExecuteSqlRawAsync(sql, cancellationToken);
        }
        finally
        {
            // Not left to the connection pool, which would keep the lock until it uses the connection again.
            if (context.Database.GetDbConnection().State == ConnectionState.Open)
                await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_unlock({SchemaLock})", CancellationToken.None);
            await context.Database.CloseConnectionAsync();
        }

        logger.LogInformation("Database schema ready.");
    }

    private const long SchemaLock = 0x484D535F444449; // any number that no other lock uses
}
