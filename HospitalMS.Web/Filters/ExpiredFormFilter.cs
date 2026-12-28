using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Core.Infrastructure;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace HospitalMS.Web.Filters;

/// <summary>
/// A form without a valid antiforgery token is refused. For a real user that means the page was left
/// open while the site was updated, so send them back to a fresh copy of it instead of a blank 400.
/// </summary>
public sealed class ExpiredFormFilter(ITempDataDictionaryFactory tempData) : IAlwaysRunResultFilter
{
    public const string Message = "This page had expired, so nothing was saved. Please try again.";

    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is not IAntiforgeryValidationFailedResult) return;

        // Scripts check the status themselves.
        var request = context.HttpContext.Request;
        if (request.Headers.XRequestedWith.Count > 0) return;

        // The form is refused before MVC's own step that saves TempData, so save it here.
        var messages = tempData.GetTempData(context.HttpContext);
        messages["Error"] = Message;
        messages.Save();
        context.Result = new LocalRedirectResult(PageOf(request));
    }

    public void OnResultExecuted(ResultExecutedContext context) { }

    /// <summary>The page on this site that held the form, or the home page if the form was elsewhere.</summary>
    private static string PageOf(HttpRequest request) =>
        Uri.TryCreate(request.Headers.Referer.ToString(), UriKind.Absolute, out var page)
        && page.Host == request.Host.Host
        && !page.PathAndQuery.StartsWith("//") && !page.PathAndQuery.StartsWith("/\\")
            ? page.PathAndQuery
            : "/";
}
