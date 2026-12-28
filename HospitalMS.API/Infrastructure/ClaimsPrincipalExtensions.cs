using System.Security.Claims;
using HospitalMS.Common.Constants;

namespace HospitalMS.API.Infrastructure;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The signed-in user's id, from the verified token. Only for endpoints that require sign-in.</summary>
    public static Guid GetUserId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("The request has no signed-in user."));

    /// <summary>
    /// Who signs an order or a report: always the caller, except that an administrator can enter it
    /// for the doctor or radiologist named in the request.
    /// </summary>
    public static Guid GetSigner(this ClaimsPrincipal user, Guid named) =>
        user.IsInRole(UserRoles.Admin) && named != Guid.Empty ? named : user.GetUserId();
}
