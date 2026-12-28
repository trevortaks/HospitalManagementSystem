using System.Security.Claims;
using HospitalMS.Business.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace HospitalMS.API.Infrastructure;

/// <summary>
/// A token stays valid until it expires, so ask the database whether its account is still active and
/// still has that role. Otherwise a deactivated user could keep working for up to an hour.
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

        if (!Guid.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            || role is null
            || !await users.IsActiveInRoleAsync(userId, role, context.HttpContext.RequestAborted))
        {
            context.Fail("The account is no longer active.");
        }
    }
}
