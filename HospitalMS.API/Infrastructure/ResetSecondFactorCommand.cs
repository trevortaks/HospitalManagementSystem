using HospitalMS.Business;
using HospitalMS.Business.Services;
using HospitalMS.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.API.Infrastructure;

/// <summary>
/// <c>dotnet HospitalMS.API.dll --reset-second-factor &lt;username&gt;</c>: removes the authenticator app of an account, for a hospital
/// whose only Admin lost the phone and the recovery codes. Whoever can run it controls the server anyway. The password stays.
/// </summary>
public static class ResetSecondFactorCommand
{
    public const string Name = "--reset-second-factor";

    public static async Task<int> RunAsync(string[] args)
    {
        var username = args.SkipWhile(a => a != Name).Skip(1).FirstOrDefault();
        if (string.IsNullOrWhiteSpace(username))
        {
            Console.Error.WriteLine($"Usage: {Name} <username>");
            return 1;
        }

        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddHospitalDataAccess(builder.Configuration);
        using var host = builder.Build();
        await using var scope = host.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();

        var id = await dbContext.Users.Where(u => u.Username == username).Select(u => (Guid?)u.Id).SingleOrDefaultAsync();
        if (id is null)
        {
            Console.Error.WriteLine("There is no such account.");
            return 2;
        }

        var removed = await AccountAdminService.ResetSecondFactorAsync(dbContext, id.Value, (null, "server operator"), CancellationToken.None);
        Console.WriteLine(removed ? "The authenticator app was removed. The password is unchanged." : "This account has no authenticator app.");
        return 0;
    }
}
