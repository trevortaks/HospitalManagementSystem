using System.Net;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Time;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("portal")]
[RequireSession]
public sealed class PortalController(IHttpClientFactory f, HospitalClock clock) : AppController(f)
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var client = Api();
        var dashboard = await GetLinkedAsync<PortalDashboardResponse>(client, "/api/portal/dashboard", cancellationToken);
        if (dashboard is null) return RedirectToAction(nameof(Link));

        await TryLogSessionAsync(client, cancellationToken);
        return View(dashboard);
    }

    /// <summary>First step of a new account: say who you are, then wait for the hospital to confirm it.</summary>
    [HttpGet("link")]
    public async Task<IActionResult> Link(CancellationToken cancellationToken)
    {
        var client = Api();
        if (await GetLinkedAsync<PortalProfileResponse>(client, "/api/portal/profile", cancellationToken) is not null)
            return RedirectToAction(nameof(Index));

        return await ShowLinkAsync(client, null, cancellationToken);
    }

    [HttpPost("link")]
    public async Task<IActionResult> Link([Bind(Prefix = "Form")] SubmitPatientLinkRequest form, CancellationToken cancellationToken)
    {
        var client = Api();
        if (!ModelState.IsValid) return await ShowLinkAsync(client, form, cancellationToken);

        var response = await client.PostAsJsonAsync("/api/portal/link-request", form, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty,
                await ApiErrorAsync(response, "Your request could not be sent. Please try again.", cancellationToken));
            return await ShowLinkAsync(client, form, cancellationToken);
        }

        return RedirectToAction(nameof(Link));
    }

    [HttpPost("link/withdraw")]
    public async Task<IActionResult> WithdrawLink(CancellationToken cancellationToken)
    {
        await Api().DeleteAsync("/api/portal/link-request", cancellationToken);
        return RedirectToAction(nameof(Link)); // shows whatever the request is now
    }

    [HttpGet("doctors")]
    public async Task<IActionResult> Doctors(CancellationToken cancellationToken) =>
        View(await GetDoctorsAsync(Api(), cancellationToken));

    /// <summary>A doctor's free times on a day, for the booking and rescheduling dialogs. The API leaves out whose the others are.</summary>
    [HttpGet("doctors/{doctorId:guid}/times")]
    public Task<IActionResult> FreeTimes(Guid doctorId, DateOnly date, int? duration, Guid? exceptId, CancellationToken cancellationToken) =>
        PassOnAsync($"/api/portal/doctors/{doctorId}/times" + BuildQueryString(
            ("date", date.ToString("yyyy-MM-dd")), ("duration", duration?.ToString()), ("exceptAppointmentId", exceptId?.ToString())), cancellationToken);

    [HttpGet("doctors/{doctorId:guid}/days")]
    public Task<IActionResult> FreeDays(Guid doctorId, DateOnly from, int? duration, Guid? exceptId, CancellationToken cancellationToken) =>
        PassOnAsync($"/api/portal/doctors/{doctorId}/days" + BuildQueryString(
            ("from", from.ToString("yyyy-MM-dd")), ("duration", duration?.ToString()), ("exceptAppointmentId", exceptId?.ToString()),
            ("days", AvailabilityService.MaxDays.ToString())), cancellationToken);

    [HttpGet("visits")]
    public async Task<IActionResult> Timeline(string? type, DateOnly? from, DateOnly? to, DateTime? before, CancellationToken cancellationToken)
    {
        var timeline = await GetLinkedAsync<PatientTimeline>(Api(), $"/api/portal/timeline{TimelineQuery(clock, type, from, to, before)}", cancellationToken);
        return timeline is null ? RedirectToAction(nameof(Link)) : View(new TimelinePage(timeline, null, null, type, from, to));
    }

    [HttpGet("appointments")]
    public async Task<IActionResult> Appointments(Guid? doctorId, CancellationToken cancellationToken) =>
        await ShowAppointmentsAsync(Api(), new BookPortalAppointmentRequest(doctorId ?? Guid.Empty, default), doctorId is not null, cancellationToken);

    [HttpPost("book-appointment")]
    public async Task<IActionResult> BookAppointment([FromForm] BookPortalAppointmentRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        if (!ModelState.IsValid)
        {
            ModelState.Clear();
            ModelState.AddModelError(string.Empty, "Choose a doctor, a date and a time.");
            return await ShowAppointmentsAsync(client, request, true, cancellationToken);
        }

        var response = await client.PostAsJsonAsync("/api/portal/appointments", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, await ApiErrorAsync(
                response, "Failed to book appointment. Please check the selected date and try again.", cancellationToken));
            return await ShowAppointmentsAsync(client, request, true, cancellationToken);
        }

        TempData["SuccessMessage"] = "Appointment requested successfully.";
        return RedirectToAction(nameof(Appointments));
    }

    [HttpPost("appointments/{id:guid}/cancel")]
    public Task<IActionResult> CancelAppointment(Guid id, CancelPortalAppointmentRequest request, CancellationToken cancellationToken) =>
        ChangeAppointmentAsync(id, "cancel", request, "Appointment cancelled.", cancellationToken);

    [HttpPost("appointments/{id:guid}/reschedule")]
    public async Task<IActionResult> RescheduleAppointment(Guid id, ReschedulePortalAppointmentRequest request, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
            return await ChangeAppointmentAsync(id, "reschedule", request, "Appointment moved. The hospital will confirm the new time.", cancellationToken);

        TempData["Error"] = "Choose a new date and time.";
        return RedirectToAction(nameof(Appointments));
    }

    [HttpGet("prescriptions")]
    public async Task<IActionResult> Prescriptions(CancellationToken cancellationToken)
    {
        var prescriptions = await GetLinkedAsync<IReadOnlyList<PortalPrescriptionResponse>>(
            Api(), "/api/portal/prescriptions", cancellationToken);
        return prescriptions is null ? RedirectToAction(nameof(Link)) : View(prescriptions);
    }

    [HttpGet("profile")]
    public async Task<IActionResult> Profile(CancellationToken cancellationToken)
    {
        var profile = await GetLinkedAsync<PortalProfileResponse>(Api(), "/api/portal/profile", cancellationToken);
        return profile is null ? RedirectToAction(nameof(Link)) : View(profile);
    }

    [HttpPost("profile")]
    public async Task<IActionResult> Profile(UpdatePortalProfileRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PatchAsJsonAsync("/api/portal/profile", request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, "Failed to update profile.");
            var existing = await client.GetFromJsonAsync<PortalProfileResponse>("/api/portal/profile", cancellationToken);
            return View(existing);
        }

        TempData["SuccessMessage"] = "Profile updated successfully.";
        return RedirectToAction(nameof(Profile));
    }

    private async Task<IActionResult> ChangeAppointmentAsync<T>(
        Guid id, string change, T request, string done, CancellationToken cancellationToken)
    {
        var response = await Api().PostAsJsonAsync($"/api/portal/appointments/{id}/{change}", request, cancellationToken);
        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = done;
        else
            TempData["Error"] = await ApiErrorAsync(response, "The appointment could not be changed. Please try again.", cancellationToken);
        return RedirectToAction(nameof(Appointments));
    }

    private async Task<IActionResult> ShowAppointmentsAsync(
        HttpClient client, BookPortalAppointmentRequest booking, bool openBooking, CancellationToken cancellationToken)
    {
        var appointments = await GetLinkedAsync<IReadOnlyList<PortalAppointmentResponse>>(
            client, "/api/portal/appointments", cancellationToken);
        if (appointments is null) return RedirectToAction(nameof(Link));

        var doctors = await GetDoctorsAsync(client, cancellationToken);
        return View("Appointments", new PortalAppointmentsViewModel(appointments, doctors, booking, openBooking));
    }

    private async Task<IActionResult> ShowLinkAsync(HttpClient client, SubmitPatientLinkRequest? form, CancellationToken cancellationToken)
    {
        var response = await client.GetAsync("/api/portal/link-request", cancellationToken);
        response.EnsureSuccessStatusCode();
        var request = response.StatusCode == HttpStatusCode.NoContent
            ? null
            : await response.Content.ReadFromJsonAsync<MyPatientLinkResponse>(cancellationToken);

        // After a refusal, start from what was sent, so only the mistake needs correcting.
        form ??= request is null
            ? new SubmitPatientLinkRequest(string.Empty, string.Empty, default, string.Empty)
            : new SubmitPatientLinkRequest(
                request.FirstName, request.LastName, request.DateOfBirth, request.PhoneNumber, request.MedicalRecordNumber);
        return View("Link", new PortalLinkViewModel(request, form));
    }

    private static async Task<IReadOnlyList<PortalDoctorResponse>> GetDoctorsAsync(HttpClient client, CancellationToken cancellationToken) =>
        await client.GetFromJsonAsync<IReadOnlyList<PortalDoctorResponse>>("/api/portal/doctors", cancellationToken) ?? [];

    private async Task TryLogSessionAsync(HttpClient client, CancellationToken cancellationToken)
    {
        try
        {
            await client.PostAsJsonAsync("/api/portal/session", new LogPortalSessionRequest(
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                Request.Headers.UserAgent.ToString()), cancellationToken);
        }
        catch
        {
            // Session logging is non-critical; never throw
        }
    }
}
