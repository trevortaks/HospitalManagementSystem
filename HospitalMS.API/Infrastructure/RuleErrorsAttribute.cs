using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace HospitalMS.API.Infrastructure;

/// <summary>
/// Turns the exceptions the services use for broken rules into the answers the API has always given:
/// 400 for invalid data, 403 for a role that may not do this, 404 for a missing record, 409 for a conflict.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class RuleErrorsAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        IActionResult? result = context.Exception switch
        {
            KeyNotFoundException => new NotFoundObjectResult(new { message = "The record was not found." }),
            ArgumentException ex => new BadRequestObjectResult(new { message = ex.Message }),
            UnauthorizedAccessException ex => new ObjectResult(new { message = ex.Message }) { StatusCode = StatusCodes.Status403Forbidden },
            // Subclasses, such as ObjectDisposedException, are faults and not broken rules.
            InvalidOperationException ex when ex.GetType() == typeof(InvalidOperationException) =>
                new ConflictObjectResult(new { message = ex.Message }),
            _ => null
        };
        if (result is null) return;

        context.Result = result;
        context.ExceptionHandled = true;
    }
}
