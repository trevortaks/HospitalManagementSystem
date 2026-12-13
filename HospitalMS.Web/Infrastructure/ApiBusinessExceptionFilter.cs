using HospitalMS.Data.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace HospitalMS.Web.Infrastructure;

/// <summary>
/// For REST endpoints, answers a business-rule exception that the action didn't handle itself
/// with a 4xx and the message (<c>{ "error": "..." }</c>, as the actions do) instead of a 500.
/// This covers database constraint violations too, which <see cref="DatabaseErrors"/> turns
/// into these exception types. Pages handle the same exceptions in <c>AppController.RunAsync</c>.
/// </summary>
public sealed class ApiBusinessExceptionFilter(ILogger<ApiBusinessExceptionFilter> logger) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.ExceptionHandled
            || !context.ActionDescriptor.EndpointMetadata.OfType<ApiControllerAttribute>().Any())
        {
            return;
        }

        var status = context.Exception switch
        {
            KeyNotFoundException => StatusCodes.Status404NotFound,
            UnauthorizedAccessException => StatusCodes.Status403Forbidden,
            ArgumentException => StatusCodes.Status400BadRequest,
            InvalidOperationException => StatusCodes.Status409Conflict,
            _ => 0
        };
        if (status == 0)
        {
            return;
        }

        logger.LogInformation(context.Exception, "Request refused with {StatusCode}", status);
        var message = context.Exception is ArgumentException { ParamName: { } param } argument
            ? argument.Message.Replace($" (Parameter '{param}')", string.Empty, StringComparison.Ordinal)
            : context.Exception.Message;
        context.Result = new ObjectResult(new { error = message }) { StatusCode = status };
        context.ExceptionHandled = true;
    }
}
