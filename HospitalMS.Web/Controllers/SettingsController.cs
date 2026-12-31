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
public sealed class SettingsController(IHttpClientFactory f, HospitalConfig hospitalConfig) : AppController(f)
{
    [HttpGet]
    public Task<IActionResult> Index(CancellationToken cancellationToken) => ShowAsync(cancellationToken);

    private async Task<IActionResult> ShowAsync(
        CancellationToken cancellationToken, HospitalProfileForm? profileForm = null, AppointmentPolicy? rulesForm = null, string? error = null)
    {
        var client = Api();
        var zone = await client.GetFromJsonAsync<TimeZoneSettingResponse>("/api/settings/time-zone", cancellationToken);
        var profile = (await client.GetFromJsonAsync<HospitalProfileResponse>("/api/settings/profile", cancellationToken))!;
        var rules = (await client.GetFromJsonAsync<AppointmentPolicy>("/api/settings/appointments", cancellationToken))!;
        var numbers = (await client.GetFromJsonAsync<PatientNumberSetting>("/api/settings/patient-numbers", cancellationToken))!;
        return View("Index", new SettingsPage(
            TimeZonePage.From(zone!, DateTime.UtcNow),
            profile, profileForm ?? HospitalProfileForm.From(profile), profileForm is null ? null : error,
            rules, rulesForm ?? rules, rulesForm is null ? null : error,
            numbers.Prefix));
    }

    [HttpPost("profile")]
    [RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<IActionResult> Profile([FromForm] HospitalProfileForm form, CancellationToken cancellationToken)
    {
        // The API checks what is in the file. This only keeps a large one out of memory.
        if (form.Logo is { Length: > LogoImage.MaxBytes })
            return await ShowAsync(cancellationToken, form, error: $"The logo can be at most {LogoImage.MaxBytes / 1024} KB.");
        byte[]? logo = null;
        if (form.Logo is { Length: > 0 } file)
        {
            using var content = new MemoryStream();
            await file.CopyToAsync(content, cancellationToken);
            logo = content.ToArray();
        }

        using var response = await Api().PutAsJsonAsync("/api/settings/profile", form.ToRequest(logo), cancellationToken);
        if (!response.IsSuccessStatusCode)
            return await ShowAsync(cancellationToken, form, error: await ApiErrorAsync(response, "The hospital's details could not be saved.", cancellationToken));

        await hospitalConfig.RefreshAsync(); // the API knows already; this is the web app's own copy
        TempData["SuccessMessage"] = "The hospital's details are saved. New documents show them from now on.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("appointments")]
    public async Task<IActionResult> Appointments(
        [Bind(Prefix = "Rules")] AppointmentPolicy rules, [Bind(Prefix = "Previous")] AppointmentPolicy previous, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return await ShowAsync(cancellationToken, rulesForm: rules, error: "Enter whole numbers.");
        using var response = await Api().PutAsJsonAsync("/api/settings/appointments", new UpdateAppointmentPolicyRequest(rules, previous), cancellationToken);
        if (!response.IsSuccessStatusCode)
            return await ShowAsync(cancellationToken, rulesForm: rules, error: await ApiErrorAsync(response, "The appointment rules could not be saved.", cancellationToken));

        await hospitalConfig.RefreshAsync();
        TempData["SuccessMessage"] = "The appointment rules are saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("patient-numbers")]
    public async Task<IActionResult> PatientNumbers(string? prefix, string? previous, CancellationToken cancellationToken)
    {
        using var response = await Api().PutAsJsonAsync("/api/settings/patient-numbers", new UpdatePatientNumberRequest(prefix, previous), cancellationToken);
        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = "The prefix is saved. New patients get it from now on.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "The prefix could not be saved.", cancellationToken);
        return RedirectToAction(nameof(Index));
    }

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

        await hospitalConfig.RefreshAsync(); // the API knows already; this is the web app's own clock
        var saved = (await response.Content.ReadFromJsonAsync<TimeZoneSettingResponse>(cancellationToken))!;
        // Doctors' hours are hospital time, so they moved, while booked appointments stayed at the same moment.
        var affected = (await client.GetFromJsonAsync<IReadOnlyList<AffectedAppointment>>("/api/doctor-schedules/affected", cancellationToken) ?? []).Count;
        TempData["SuccessMessage"] = $"Times are now shown in {saved.TimeZone}."
            + (affected == 0 ? "" : $" {affected} upcoming appointment{(affected == 1 ? " does" : "s do")} not fit the doctors' hours. Nothing was changed; see Doctor Schedules.");
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>The logo on documents, for everyone who is signed in.</summary>
[Route("hospital-logo")]
[RequireSession]
public sealed class HospitalLogoController(IHttpClientFactory f) : AppController(f)
{
    [HttpGet("{version:long}")]
    public async Task<IActionResult> Get(long version, CancellationToken cancellationToken)
    {
        using var response = await Api().GetAsync($"/api/hospital-logo/{version}", cancellationToken);
        if (response.Content.Headers.ContentType?.MediaType is not ("image/png" or "image/jpeg") || !response.IsSuccessStatusCode) return NotFound();
        Response.Headers.CacheControl = "private, max-age=86400, immutable"; // a saved version never changes
        return File(await response.Content.ReadAsByteArrayAsync(cancellationToken), response.Content.Headers.ContentType.MediaType);
    }
}
