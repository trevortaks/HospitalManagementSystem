using System.Net;
using System.Text;
using HospitalMS.Business;
using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("appointments")]
[RequireSession]
public sealed class AppointmentsController(IHttpClientFactory f) : AppController(f)
{

    [HttpGet]
    public async Task<IActionResult> Index(
        [FromQuery] Guid? patientId,
        [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        var client = Api();
        var qs = BuildQueryString(("patientId", patientId?.ToString()), ("status", status));
        var appointments = await client.GetFromJsonAsync<IReadOnlyList<AppointmentResponse>>(
            $"/api/appointments{qs}", cancellationToken) ?? [];

        ViewBag.PatientId = patientId;
        ViewBag.StatusFilter = status;
        return View(appointments);
    }

    [HttpGet("create")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public IActionResult Create()
    {
        var start = DateTime.UtcNow.Date.AddDays(1).AddHours(9);
        return View(new CreateAppointmentForm { StartsAtUtc = start, EndsAtUtc = start.AddMinutes(30) });
    }

    [HttpPost("create")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Create(CreateAppointmentForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(form);

        var response = await Api().PostAsJsonAsync("/api/appointments", form.ToRequest(), cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, await ApiErrorAsync(response, "Failed to create appointment.", cancellationToken));
            return View(form);
        }

        TempData["SuccessMessage"] = "Appointment scheduled.";
        return RedirectToAction("Index");
    }

    /// <summary>Patient matches for the booking form's search box.</summary>
    [HttpGet("patient-search")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> SearchPatients(string? q, CancellationToken cancellationToken)
    {
        var patients = await Api().GetFromJsonAsync<IReadOnlyList<PatientSearchResult>>(
            $"/api/patients/search{BuildQueryString(("q", q))}", cancellationToken) ?? [];
        return Json(patients.Select(p => new
        {
            id = p.Id,
            label = $"{p.Name} ({p.MedicalRecordNumber})",
            detail = $"Born {p.DateOfBirth:d MMM yyyy}"
        }));
    }

    /// <summary>Doctor matches for the booking form's search box; every doctor when nothing is typed.</summary>
    [HttpGet("doctor-search")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> SearchDoctors(string? q, CancellationToken cancellationToken)
    {
        var words = (q ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var doctors = await GetStaffAsync(Api(), cancellationToken, UserRoles.Doctor);
        return Json(doctors
            .Where(d => words.All(w => d.Name.Contains(w, StringComparison.OrdinalIgnoreCase)))
            .Take(20)
            .Select(d => new { id = d.Id, label = d.Name }));
    }

    [HttpGet("{id:guid}/edit")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var appointment = await GetAppointmentAsync(id, cancellationToken);
        if (appointment is null) return NotFound();

        ViewBag.Appointment = appointment;
        return View(new AppointmentForm
        {
            StartsAtUtc = appointment.ScheduledAtUtc,
            EndsAtUtc   = appointment.EndsAtUtc,
            Type        = appointment.Type,
            Reason      = appointment.Reason,
            Notes       = appointment.Notes
        });
    }

    [HttpPost("{id:guid}/edit")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Edit(Guid id, AppointmentForm form, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var response = await Api().PutAsJsonAsync($"/api/appointments/{id}", form.ToUpdateRequest(), cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                TempData["SuccessMessage"] = "Appointment updated.";
                return RedirectToAction("Index");
            }
            ModelState.AddModelError(string.Empty, await ApiErrorAsync(response, "Failed to update appointment.", cancellationToken));
        }

        ViewBag.Appointment = await GetAppointmentAsync(id, cancellationToken);
        return View(form);
    }

    /// <summary>The appointment as an iCalendar file, which Outlook, Google Calendar and Apple Calendar can all import.</summary>
    [HttpGet("{id:guid}/calendar.ics")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist)]
    public async Task<IActionResult> CalendarFile(Guid id, CancellationToken cancellationToken)
    {
        var appointment = await GetAppointmentAsync(id, cancellationToken);
        return appointment is null
            ? NotFound()
            : File(Encoding.UTF8.GetBytes(AppointmentCalendar.ToIcs(appointment)), "text/calendar", $"appointment-{appointment.ScheduledAtUtc:yyyyMMdd-HHmm}.ics");
    }

    private async Task<AppointmentResponse?> GetAppointmentAsync(Guid id, CancellationToken cancellationToken)
    {
        using var response = await Api().GetAsync($"/api/appointments/{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<AppointmentResponse>(cancellationToken);
    }

    [HttpPost("{id:guid}/vitals")]
    public async Task<IActionResult> RecordVitals(Guid id, [FromForm] RecordAppointmentVitalsRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PostAsJsonAsync($"/api/appointments/{id}/vitals", request, cancellationToken);

        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = "Vitals recorded.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "Failed to record vitals.", cancellationToken);

        var returnUrl = Request.Form["returnUrl"].FirstOrDefault();
        return Redirect(string.IsNullOrEmpty(returnUrl) ? "/appointments" : returnUrl);
    }

    [HttpPost("{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, string status, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PatchAsJsonAsync($"/api/appointments/{id}/status",
            new PatchAppointmentStatusRequest(status), cancellationToken);

        if (response.IsSuccessStatusCode && status == "InProgress")
            return RedirectToAction("Index", "AppointmentOrders", new { id });

        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = $"Appointment marked {StatusLabel(status)}.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "Failed to update appointment status.", cancellationToken);

        var returnUrl = Request.Form["returnUrl"].FirstOrDefault();
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : RedirectToAction("Index");
    }

    private static string StatusLabel(string status) => status switch
    {
        "InProgress" => "in progress",
        "NoShow"     => "no-show",
        _            => status.ToLowerInvariant()
    };

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, string? reason, CancellationToken cancellationToken)
    {
        var client = Api();
        await client.PatchAsJsonAsync($"/api/appointments/{id}/cancel",
            new CancelAppointmentRequest(reason), cancellationToken);
        TempData["SuccessMessage"] = "Appointment cancelled.";
        return RedirectToAction("Index");
    }


}
