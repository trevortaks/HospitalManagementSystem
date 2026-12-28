using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace HospitalMS.Web.Filters;

/// <summary>Turns a refused or missing API response into a readable page instead of a server error.</summary>
public sealed class ApiErrorFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not HttpRequestException { StatusCode: { } status }) return;

        switch (status)
        {
            case HttpStatusCode.Unauthorized: // the sign-in token has expired
                context.HttpContext.Session.Clear();
                context.Result = new RedirectToActionResult("Login", "Auth", null);
                break;
            case HttpStatusCode.Forbidden:
                context.Result = new ViewResult { ViewName = "Forbidden", StatusCode = StatusCodes.Status403Forbidden };
                break;
            case HttpStatusCode.NotFound:
                context.Result = new ViewResult { ViewName = "NotFound", StatusCode = StatusCodes.Status404NotFound };
                break;
            default:
                return;
        }

        context.ExceptionHandled = true;
    }
}
