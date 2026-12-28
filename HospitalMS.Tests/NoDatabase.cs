using System.Data.Common;
using HospitalMS.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalMS.Tests;

/// <summary>Lets the API start without a database, for tests of requests that must be refused before they need one.</summary>
internal static class NoDatabase
{
    public static void RemoveDatabase(this IServiceCollection services) =>
        services.AddDbContext<HospitalDbContext>(options =>
            options.AddInterceptors(new NoConnection(), new NoCommands()).ReplaceService<IMigrator, NoMigrations>());

    private sealed class NoConnection : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class NoCommands : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(0));
    }

    private sealed class NoMigrations : IMigrator
    {
        public void Migrate(string? targetMigration = null) { }
        public Task MigrateAsync(string? targetMigration = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public string GenerateScript(string? fromMigration = null, string? toMigration = null, MigrationsSqlGenerationOptions options = default) => "";
        public bool HasPendingModelChanges() => false;
    }
}
