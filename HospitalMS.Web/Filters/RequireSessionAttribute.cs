using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace HospitalMS.Web.Filters;

/// <summary>
/// Requires a signed-in user, and one of <paramref name="roles"/> when given. The API enforces
/// access; the roles here only spare users a form the API would refuse.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireSessionAttribute(params string[] roles) : Attribute, IActionFilter
{
    private const string TokenSessionKey = "jwt_token";

    public void OnActionExecuting(ActionExecutingContext context)
    {
        var token = context.HttpContext.Session.GetString(TokenSessionKey);
        if (string.IsNullOrEmpty(token))
        {
            context.Result = new RedirectToActionResult("Login", "Auth", null);
        }
        else if (roles.Length > 0 && !roles.Contains(context.HttpContext.Session.GetString("role")))
        {
            context.Result = new ViewResult { ViewName = "Forbidden", StatusCode = StatusCodes.Status403Forbidden };
        }
    }

    public void OnActionExecuted(ActionExecutedContext context) { }
}
