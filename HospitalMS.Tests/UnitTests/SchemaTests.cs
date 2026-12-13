using HospitalMS.Data.Extensions;
using HospitalMS.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.UnitTests;

/// <summary>
/// The EF model is the single source of the database schema; migrations carry every change.
/// </summary>
public sealed class SchemaTests
{
    // Npgsql provider without a server: these checks never open a connection.
    private static HospitalDbContext CreateNpgsqlContext() =>
        new(new DbContextOptionsBuilder<HospitalDbContext>()
            .UseNpgsql("Host=unused.invalid;Database=unused")
            .Options);

    [Fact]
    public void Model_HasNoChangesMissingFromMigrations()
    {
        using var context = CreateNpgsqlContext();

        // Fails when an entity or its configuration changed without a migration. Fix with:
        // dotnet ef migrations add <Name> --project HospitalMS.Data --startup-project HospitalMS.Data --output-dir Persistence/Migrations
        Assert.False(context.Database.HasPendingModelChanges(),
            "The EF model has changes that no migration contains. Add a migration (see README, 'Database schema').");
    }

    [Fact]
    public void FirstMigration_IsTheBaseline()
    {
        using var context = CreateNpgsqlContext();

        var first = context.Database.GetMigrations().First();

        Assert.EndsWith("_" + DataAccessExtensions.BaselineMigration, first);
    }
}
