using System.Text;
using HospitalMS.Business;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence.Entities;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("appointments")]
[RequireSession]
public sealed class AppointmentsController(IHttpClientFactory f, HospitalTime time) : AppController(f)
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
    public async Task<IActionResult> Create(Guid? doctorUserId, DateTime? startsAt, CancellationToken cancellationToken)
    {
        var start = startsAt ?? time.Today.AddDays(1).ToDateTime(new TimeOnly(9, 0));
        var doctor = doctorUserId is null
            ? null
            : (await GetStaffAsync(Api(), cancellationToken, UserRoles.Doctor)).FirstOrDefault(d => d.Id == doctorUserId);
        ModelState.Clear(); // the query's values are only suggestions
        return View(new CreateAppointmentForm
        {
            StartsAt = start, EndsAt = start.AddMinutes(30), DoctorUserId = doctor?.Id, DoctorSearch = doctor?.Name
        });
    }

    /// <summary>A week, of one doctor or of everyone. Doctors start with their own.</summary>
    [HttpGet("calendar")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist)]
    public async Task<IActionResult> Calendar(DateOnly? from, Guid? doctorUserId, CancellationToken cancellationToken)
    {
        var role = HttpContext.Session.GetString("role");
        if (doctorUserId is null && role == UserRoles.Doctor)
            doctorUserId = Guid.Parse(HttpContext.Session.GetString("userId")!);
        if (doctorUserId == Guid.Empty) doctorUserId = null;

        // Keeps the arithmetic below away from the ends of the calendar.
        var today = time.Today;
        var day = from is { } wanted && wanted > today.AddYears(-20) && wanted < today.AddYears(20) ? wanted : today;
        var monday = day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
        var sunday = monday.AddDays(6);

        var client = Api();
        var doctorsTask = GetStaffAsync(client, cancellationToken, UserRoles.Doctor);
        var appointmentsTask = client.GetFromJsonAsync<IReadOnlyList<AppointmentResponse>>("/api/appointments" + BuildQueryString(
            ("fromUtc", $"{time.StartOf(monday):O}"), ("toUtc", $"{time.StartOf(sunday.AddDays(1)):O}"),
            ("doctorUserId", doctorUserId?.ToString())), cancellationToken);

        DoctorAvailabilityResponse? availability = null;
        var conflicts = 0;
        if (doctorUserId is not null)
        {
            var schedule = await GetIfFoundAsync<DoctorScheduleResponse>(client, $"/api/doctors/{doctorUserId}/schedule", cancellationToken);
            if (schedule is null) return NotFound();
            conflicts = schedule.Conflicts.Count;

            var first = monday > today ? monday : today;
            if (first <= sunday && sunday <= today.AddDays(AppointmentBooking.MaxDaysAhead))
                availability = await GetIfFoundAsync<DoctorAvailabilityResponse>(client,
                    $"/api/doctors/{doctorUserId}/availability?from={first:yyyy-MM-dd}&days={sunday.DayNumber - first.DayNumber + 1}", cancellationToken);
        }

        return View(new AppointmentWeekViewModel(
            monday, await doctorsTask, doctorUserId,
            [.. (await appointmentsTask ?? []).Where(a => a.Status is not (AppointmentStatus.Cancelled or AppointmentStatus.NoShow))],
            availability, conflicts, role != UserRoles.Nurse));
    }

    /// <summary>A doctor's free times from a day on, for the booking form.</summary>
    [HttpGet("free-times")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> FreeTimes(
        Guid doctorId, DateOnly date, int durationMinutes, Guid? patientId, Guid? movingAppointmentId, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest();
        using var response = await Api().GetAsync($"/api/doctors/{doctorId}/availability" + BuildQueryString(
            ("from", $"{date:yyyy-MM-dd}"), ("days", $"{Models.FreeTimes.Days}"), ("durationMinutes", $"{durationMinutes}"),
            ("patientId", patientId?.ToString()), ("movingAppointmentId", movingAppointmentId?.ToString())), cancellationToken);
        return await FreeTimesAsync(response, time, cancellationToken);
    }

    [HttpPost("create")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Create(CreateAppointmentForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(form);

        var response = await Api().PostAsJsonAsync("/api/appointments", form.ToRequest(time), cancellationToken);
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
            StartsAt = time.ToLocal(appointment.ScheduledAtUtc),
            EndsAt   = time.ToLocal(appointment.EndsAtUtc),
            Type     = appointment.Type,
            Reason   = appointment.Reason,
            Notes    = appointment.Notes
        });
    }

    [HttpPost("{id:guid}/edit")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Edit(Guid id, AppointmentForm form, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var response = await Api().PutAsJsonAsync($"/api/appointments/{id}", form.ToUpdateRequest(time), cancellationToken);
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

    private Task<AppointmentResponse?> GetAppointmentAsync(Guid id, CancellationToken cancellationToken) =>
        GetIfFoundAsync<AppointmentResponse>(Api(), $"/api/appointments/{id}", cancellationToken);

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
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : RedirectToAction("Index");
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
            TempData["SuccessMessage"] = $"Appointment marked {ViewHelpers.StatusLabel(status).ToLowerInvariant()}.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "Failed to update appointment status.", cancellationToken);

        var returnUrl = Request.Form["returnUrl"].FirstOrDefault();
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : RedirectToAction("Index");
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, string? reason, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PatchAsJsonAsync($"/api/appointments/{id}/cancel",
            new CancelAppointmentRequest(reason), cancellationToken);
        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = "Appointment cancelled.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "The appointment could not be cancelled.", cancellationToken);
        return RedirectToAction("Index");
    }


}
