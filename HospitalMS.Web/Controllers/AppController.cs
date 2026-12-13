using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

/// <summary>
/// Base class for the MVC pages. Pages call the business services in-process; these
/// helpers turn a service's business-rule exceptions into messages fit for a toast or a
/// form error, and expose the signed-in user.
/// </summary>
public abstract partial class AppController : Controller
{
    protected Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    protected bool InAnyRole(params string[] roles) => roles.Any(User.IsInRole);

    /// <summary>
    /// Runs a service call, catching the exceptions services use to report a rule violation.
    /// A form that failed validation (a required field left empty, a value of the wrong type)
    /// is refused before the service runs: the field errors stay in ModelState for the form's
    /// <c>asp-validation-for</c> spans, and the result carries a summary for the form or a toast.
    /// </summary>
    protected async Task<ServiceResult<T>> RunAsync<T>(Func<Task<T>> action, string fallback)
    {
        if (!ModelState.IsValid)
        {
            return ServiceResult<T>.Failure(ValidationSummary());
        }

        try
        {
            return ServiceResult<T>.Success(await action());
        }
        catch (Exception ex) when (IsBusinessError(ex))
        {
            return ServiceResult<T>.Failure(ErrorMessage(ex, fallback));
        }
    }

    protected Task<ServiceResult<bool>> RunAsync(Func<Task> action, string fallback) =>
        RunAsync(async () => { await action(); return true; }, fallback);

    /// <summary>
    /// Runs a service call and reports the outcome as a toast: <paramref name="success"/> when it
    /// works (if given), otherwise the service's message or <paramref name="fallback"/>.
    /// </summary>
    protected async Task<bool> RunWithToastAsync(Func<Task> action, string fallback, string? success = null)
    {
        var result = await RunAsync(action, fallback);
        if (result.Ok)
        {
            if (success is not null) TempData["SuccessMessage"] = success;
        }
        else
        {
            TempData["Error"] = result.Error;
        }

        return result.Ok;
    }

    /// <summary>"Please correct: First name is required. Date of birth: 'abc' is not valid."</summary>
    private string ValidationSummary()
    {
        var messages = ModelState
            .Where(entry => entry.Value is { Errors.Count: > 0 })
            .SelectMany(entry => entry.Value!.Errors.Select(error =>
                string.IsNullOrWhiteSpace(error.ErrorMessage) ? $"{entry.Key} is not valid." : error.ErrorMessage))
            .Distinct()
            .ToList();
        var shown = string.Join(" ", messages.Take(3));
        return messages.Count > 3 ? $"Please correct: {shown} (and {messages.Count - 3} more)" : $"Please correct: {shown}";
    }

    private static bool IsBusinessError(Exception ex) =>
        ex is KeyNotFoundException or InvalidOperationException or ArgumentException or UnauthorizedAccessException;

    private static string ErrorMessage(Exception ex, string fallback)
    {
        var message = ex is ArgumentException ? ParameterSuffix().Replace(ex.Message, string.Empty) : ex.Message;
        return string.IsNullOrWhiteSpace(message) || message.Length > 200 ? fallback : message.Trim();
    }

    [GeneratedRegex(@"\s*\(Parameter '[^']*'\)$")]
    private static partial Regex ParameterSuffix();
}

public readonly record struct ServiceResult<T>(bool Ok, T? Value, string? Error)
{
    public static ServiceResult<T> Success(T value) => new(true, value, null);
    public static ServiceResult<T> Failure(string error) => new(false, default, error);
}
