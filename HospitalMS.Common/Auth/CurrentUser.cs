using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace HospitalMS.Common.Auth;

/// <summary>Who is making this request, from the verified token and never from the request's own data.</summary>
public interface ICurrentUser
{
    Guid Id { get; }
    string Role { get; }
}

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid Id => Guid.Parse(Require(ClaimTypes.NameIdentifier));
    public string Role => Require(ClaimTypes.Role);

    private string Require(string claim) =>
        accessor.HttpContext?.User.FindFirstValue(claim)
        ?? throw new UnauthorizedAccessException("This needs a signed-in user.");
}
