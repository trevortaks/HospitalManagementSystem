using HospitalMS.Common.Constants;
using HospitalMS.Data.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>The question of a recovery test: can this release work with that database?</summary>
public sealed class DatabaseCheckTests : IAsyncLifetime
{
    private readonly PostgresDatabase _database = new();
    private ServiceProvider _services = null!;

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        _services = new ServiceCollection().AddLogging().AddScoped(_ => _database.CreateContext()).BuildServiceProvider();
    }

    public async Task DisposeAsync()
    {
        await _services.DisposeAsync();
        await _database.DisposeAsync();
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var context = _database.CreateContext();
        await context.Database.ExecuteSqlRawAsync(sql);
    }

    [PostgresFact]
    public async Task ACurrentDatabase_IsReadCompletely_AndNotChanged()
    {
        await _services.InitializeHospitalDatabaseAsync();
        await using var context = _database.CreateContext();
        context.Add(TestFixtures.CreateUser(role: UserRoles.Admin));
        await context.SaveChangesAsync();

        var result = await _services.CheckDatabaseAsync(migrate: false);
        Assert.Equal(new DatabaseCheckResult(DatabaseCheck.Current, 0, context.Model.GetEntityTypes().Count()), result);
        Assert.True(result.IsUsable);

        await ExecuteAsync("""ALTER TABLE "Payments" DROP COLUMN "Method" """);
        result = await _services.CheckDatabaseAsync(migrate: false);
        Assert.False(result.IsUsable);
        Assert.Equal("Payment", result.UnreadableRecord);
    }

    [PostgresFact]
    public async Task AnEmptyDatabase_IsNotTakenForABackup()
    {
        var result = await _services.CheckDatabaseAsync(migrate: true);
        Assert.Equal(DatabaseCheck.NotHospitalMS, result.Schema);
        Assert.False(result.IsUsable);
        await using var context = _database.CreateContext();
        Assert.Empty(await context.Database.GetAppliedMigrationsAsync());
    }

    [PostgresFact]
    public async Task ADatabaseOfAnEarlierRelease_IsBroughtUpToDate_OnlyWhenAsked()
    {
        await using (var context = _database.CreateContext())
            await context.Database.MigrateAsync(context.Database.GetMigrations().First());

        var result = await _services.CheckDatabaseAsync(migrate: false);
        Assert.Equal(DatabaseCheck.Older, result.Schema);
        Assert.False(result.IsUsable);
        Assert.True(result.PendingMigrations > 0);

        Assert.True((await _services.CheckDatabaseAsync(migrate: true)).IsUsable);
    }

    [PostgresFact]
    public async Task ADatabaseOfALaterRelease_IsRefused()
    {
        await _services.InitializeHospitalDatabaseAsync();
        await ExecuteAsync("""INSERT INTO "__EFMigrationsHistory" VALUES ('29990101000000_FromTheFuture', '10.0.0')""");
        Assert.Equal(DatabaseCheck.Newer, (await _services.CheckDatabaseAsync(migrate: true)).Schema);
    }
}
