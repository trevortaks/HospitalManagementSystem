using System.Security.Claims;
using HospitalMS.Business.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace HospitalMS.API.Infrastructure;

/// <summary>
/// A token stays valid until it expires, so ask the database whether its account is still active and
/// still has that role, and whether its sessions were ended since. Otherwise a deactivated user could
/// keep working for up to an hour.
/// </summary>
public static class CurrentAccountCheck
{
    public static IServiceCollection AddCurrentAccountCheck(this IServiceCollection services) =>
        services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            options.Events = new JwtBearerEvents { OnTokenValidated = CheckAsync });

    private static async Task CheckAsync(TokenValidatedContext context)
    {
        var users = context.HttpContext.RequestServices.GetRequiredService<IUserService>();
        var role = context.Principal?.FindFirstValue(ClaimTypes.Role);

        var stamp = context.Principal?.FindFirstValue(IUserService.SessionStampClaim);

        if (!Guid.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            || role is null
            || !await users.IsCurrentAsync(userId, role, Guid.TryParse(stamp, out var value) ? value : null, context.HttpContext.RequestAborted))
        {
            context.Fail("The account is no longer active.");
        }
    }
}
