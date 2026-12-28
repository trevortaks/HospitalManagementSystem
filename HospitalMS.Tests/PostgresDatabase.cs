using HospitalMS.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HospitalMS.Tests;

/// <summary>
/// Runs only when HOSPITALMS_TEST_POSTGRES names a PostgreSQL server (see TESTING.md), as it does in CI.
/// Unique indexes, locks and the schema script do not exist in EF Core's in-memory provider.
/// </summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (PostgresDatabase.Server is null) Skip = $"Set {PostgresDatabase.Variable} to run this test.";
    }
}

/// <summary>A new, empty database on the test server, dropped again when disposed.</summary>
public sealed class PostgresDatabase : IAsyncLifetime
{
    public const string Variable = "HOSPITALMS_TEST_POSTGRES";
    public static readonly string? Server = Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } value ? value : null;

    private readonly string _name = $"hospitalms_test_{Guid.NewGuid():N}";

    public string ConnectionString => new NpgsqlConnectionStringBuilder(Server) { Database = _name, IncludeErrorDetail = true }.ToString();

    public HospitalDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<HospitalDbContext>().UseNpgsql(ConnectionString).Options);

    public Task InitializeAsync() => Server is null ? Task.CompletedTask : OnServerAsync($"CREATE DATABASE {_name}");

    public Task DisposeAsync() => Server is null ? Task.CompletedTask : OnServerAsync($"DROP DATABASE IF EXISTS {_name} WITH (FORCE)");

    private static async Task OnServerAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Server);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
