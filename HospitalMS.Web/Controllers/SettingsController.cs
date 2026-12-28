using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

/// <summary>Settings of the hospital, for Admins.</summary>
[Route("settings")]
[RequireSession(UserRoles.Admin)]
public sealed class SettingsController(IHttpClientFactory f, HospitalTimeZone hospitalTimeZone) : AppController(f)
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => View(TimeZonePage.From(
        (await Api().GetFromJsonAsync<TimeZoneSettingResponse>("/api/settings/time-zone", cancellationToken))!, DateTime.UtcNow));

    [HttpPost("time-zone")]
    public async Task<IActionResult> TimeZone(string? timeZone, string? previous, CancellationToken cancellationToken)
    {
        var client = Api();
        using var response = await client.PutAsJsonAsync("/api/settings/time-zone", new UpdateTimeZoneRequest(timeZone, previous), cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            TempData["Error"] = await ApiErrorAsync(response, "The time zone could not be saved.", cancellationToken);
            return RedirectToAction(nameof(Index));
        }

        await hospitalTimeZone.RefreshAsync(); // the API knows already; this is the web app's own clock
        var saved = (await response.Content.ReadFromJsonAsync<TimeZoneSettingResponse>(cancellationToken))!;
        // Doctors' hours are hospital time, so they moved, while booked appointments stayed at the same moment.
        var affected = (await client.GetFromJsonAsync<IReadOnlyList<AffectedAppointment>>("/api/doctor-schedules/affected", cancellationToken) ?? []).Count;
        TempData["SuccessMessage"] = $"Times are now shown in {saved.TimeZone}."
            + (affected == 0 ? "" : $" {affected} upcoming appointment{(affected == 1 ? " does" : "s do")} not fit the doctors' hours. Nothing was changed; see Doctor Schedules.");
        return RedirectToAction(nameof(Index));
    }
}
