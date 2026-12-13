using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Filters;

namespace HospitalMS.Web.Filters;

/// <summary>
/// Requires a signed-in user (the sign-in cookie) and keeps the session values the views
/// read (<c>username</c>, <c>role</c>, <c>userId</c>) in step with the cookie, so a session
/// that expired before the cookie is rebuilt instead of showing an anonymous layout.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireSessionAttribute : AuthorizeAttribute, IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true) return;

        var session = context.HttpContext.Session;
        if (!string.IsNullOrEmpty(session.GetString(SessionKeys.UserId))) return;

        session.SetString(SessionKeys.Username, user.Identity.Name ?? string.Empty);
        session.SetString(SessionKeys.Role, user.FindFirstValue(ClaimTypes.Role) ?? string.Empty);
        session.SetString(SessionKeys.UserId, user.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty);
    }

    public void OnActionExecuted(ActionExecutedContext context) { }
}

public static class SessionKeys
{
    public const string Username = "username";
    public const string Role = "role";
    public const string UserId = "userId";
}
