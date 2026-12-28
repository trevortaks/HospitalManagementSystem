using System.Security.Claims;

namespace HospitalMS.API.Infrastructure;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The signed-in user's id, from the verified token. Only for endpoints that require sign-in.</summary>
    public static Guid GetUserId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("The request has no signed-in user."));
}
