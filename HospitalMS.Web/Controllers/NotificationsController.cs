using HospitalMS.Business.Models;
using HospitalMS.Common.Time;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

/// <summary>What happened and concerns the signed-in person.</summary>
[Route("notifications")]
[RequireSession]
public sealed class NotificationsController(IHttpClientFactory f, HospitalClock clock) : AppController(f)
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken, bool unread = false, int page = 1)
    {
        var loaded = DateTime.UtcNow;
        var url = "/api/notifications" + BuildQueryString(("unread", unread ? "true" : null), ("page", page.ToString()));
        return View(new NotificationsPage((await Api().GetFromJsonAsync<NotificationsResponse>(url, cancellationToken))!, unread, loaded));
    }

    /// <summary>Marks it as read and goes to what it is about. The address comes from the notification, not from the browser.</summary>
    [HttpPost("{id:guid}/open")]
    public async Task<IActionResult> Open(Guid id, CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsync($"/api/notifications/{id}/read", null, cancellationToken);
        if (!response.IsSuccessStatusCode) return Failed(await ApiErrorAsync(response, "This notification could not be opened.", cancellationToken));
        var notification = (await response.Content.ReadFromJsonAsync<NotificationResponse>(cancellationToken))!;
        return LocalRedirect(NotificationText.Show(notification, Role, clock).Url ?? "/notifications");
    }

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, string? returnUrl, CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsync($"/api/notifications/{id}/read", null, cancellationToken);
        return response.IsSuccessStatusCode ? Return(returnUrl, "/notifications") : Failed(await ApiErrorAsync(response, "This did not work. Please try again.", cancellationToken));
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead(string? upTo, CancellationToken cancellationToken)
    {
        if (!DateTime.TryParse(upTo, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out var at)) return RedirectToAction(nameof(Index));
        using var response = await Api().PostAsJsonAsync("/api/notifications/read-all", new MarkNotificationsReadRequest(at), cancellationToken);
        return response.IsSuccessStatusCode ? RedirectToAction(nameof(Index)) : Failed(await ApiErrorAsync(response, "This did not work. Please try again.", cancellationToken));
    }

    [HttpGet("preferences")]
    public async Task<IActionResult> Preferences(CancellationToken cancellationToken) =>
        View((await Api().GetFromJsonAsync<NotificationPreferences>("/api/notifications/preferences", cancellationToken))!);

    [HttpPost("preferences")]
    public async Task<IActionResult> Preferences(string[]? shown, string[]? on, bool contact, bool emails, bool sms, CancellationToken cancellationToken)
    {
        var request = new UpdateNotificationPreferencesRequest([.. (shown ?? []).Except(on ?? [])], contact ? new ContactChoice(emails, sms) : null);
        using var response = await Api().PutAsJsonAsync("/api/notifications/preferences", request, cancellationToken);
        if (response.IsSuccessStatusCode) TempData["SuccessMessage"] = "Your choices are saved.";
        else TempData["Error"] = await ApiErrorAsync(response, "Your choices could not be saved.", cancellationToken);
        return RedirectToAction(nameof(Preferences));
    }

    private RedirectToActionResult Failed(string problem)
    {
        TempData["Error"] = problem;
        return RedirectToAction(nameof(Index));
    }
}
