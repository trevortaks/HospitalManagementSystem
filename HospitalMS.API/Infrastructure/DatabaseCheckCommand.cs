using System.Text.Json;
using HospitalMS.Business;
using HospitalMS.Data.Extensions;

namespace HospitalMS.API.Infrastructure;

/// <summary>
/// <c>dotnet HospitalMS.API.dll --check-database [--migrate]</c>: says as JSON whether this release can use the
/// configured database, without serving anything. Exit code 0 means yes.
/// </summary>
public static class DatabaseCheckCommand
{
    public const string Name = "--check-database";

    public static async Task<int> RunAsync(string[] args)
    {
        var builder = Host.CreateApplicationBuilder([.. args.Where(a => a is not (Name or "--migrate"))]);
        builder.Logging.ClearProviders(); // only the answer goes to the output
        builder.Services.AddHospitalDataAccess(builder.Configuration);
        using var host = builder.Build();
        DatabaseCheckResult result;
        try
        {
            result = await host.Services.CheckDatabaseAsync(migrate: args.Contains("--migrate"));
        }
        catch (Exception ex)
        {
            // The message can name the server and the user, so only the kind of error is told.
            result = new DatabaseCheckResult($"could not be checked ({ex.GetType().Name})", 0, 0);
        }

        Console.WriteLine(JsonSerializer.Serialize(result, JsonSerializerOptions.Web));
        return result.IsUsable ? 0 : 2;
    }
}
