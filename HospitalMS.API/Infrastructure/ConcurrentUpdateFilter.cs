using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.API.Infrastructure;

/// <summary>
/// Two requests changed the same row at once and this one read it first, so nothing was saved:
/// answer 409 with a message instead of a server error.
/// </summary>
public sealed class ConcurrentUpdateFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not DbUpdateConcurrencyException) return;

        context.Result = new ConflictObjectResult(new
        {
            message = "Someone else changed this record at the same time. Reload the page and try again."
        });
        context.ExceptionHandled = true;
    }
}
