using System.Net;
using System.Text;
using HospitalMS.Business;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence.Entities;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("appointments")]
[RequireSession]
public sealed class AppointmentsController(IHttpClientFactory f, HospitalClock clock, AppointmentPolicy rules) : AppController(f)
{
    private const int PageSize = 25;

    [HttpGet]
    public async Task<IActionResult> Index(AppointmentFilter filter, CancellationToken cancellationToken, int page = 1)
    {
        var client = Api();
        var qs = BuildQueryString(
            ("PatientId", filter.PatientId?.ToString()), ("DoctorUserId", filter.DoctorUserId?.ToString()),
            ("Status", filter.Status), ("Text", filter.Text),
            ("FromUtc", filter.From is { } from ? Utc(clock.Day(from).FromUtc) : null),
            ("ToUtc", filter.To is { } to ? Utc(clock.Day(to).ToUtc) : null),
            ("page", page.ToString()), ("pageSize", PageSize.ToString()));
        var results = client.GetFromJsonAsync<PagedResult<AppointmentResponse>>($"/api/appointments/search{qs}", cancellationToken);
        var doctors = GetStaffAsync(client, cancellationToken, UserRoles.Doctor);
        return View(new AppointmentListViewModel((await results)!, filter, await doctors));
    }

    [HttpGet("calendar")]
    public async Task<IActionResult> Calendar(DateOnly? date, Guid? doctorUserId, string? status, CancellationToken cancellationToken, string view = CalendarViewModel.Week)
    {
        if (view is not (CalendarViewModel.Day or CalendarViewModel.Month)) view = CalendarViewModel.Week;
        var day = date is { Year: >= 2000 and <= 2200 } ? date.Value : clock.Today;
        // A doctor starts with their own calendar; "all doctors" is an empty choice in the form.
        if (Role == UserRoles.Doctor && !Request.Query.ContainsKey("doctorUserId")) doctorUserId = UserId;

        var client = Api();
        var (from, to) = CalendarViewModel.Range(view, day);
        var appointments = client.GetFromJsonAsync<IReadOnlyList<AppointmentResponse>>("/api/appointments" + BuildQueryString(
            ("doctorUserId", doctorUserId?.ToString()), ("fromUtc", Utc(clock.Day(from).FromUtc)), ("toUtc", Utc(clock.Day(to).ToUtc))), cancellationToken);
        var doctors = GetStaffAsync(client, cancellationToken, UserRoles.Doctor);
        IReadOnlyList<DoctorDayResponse> times = [];
        if (doctorUserId is not null)
        {
            // Not found: a doctor who has left still has a calendar to look back on.
            using var response = await client.GetAsync($"/api/doctor-schedules/{doctorUserId}/days?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}", cancellationToken);
            if (response.IsSuccessStatusCode) times = (await response.Content.ReadFromJsonAsync<IReadOnlyList<DoctorDayResponse>>(cancellationToken))!;
        }

        var byDay = (await appointments ?? []).Where(a => CalendarViewModel.Shows(status, a)).ToLookup(a => clock.LocalDate(a.ScheduledAtUtc));
        return View(new CalendarViewModel
        {
            View = view, Date = day, Today = clock.Today, DoctorUserId = doctorUserId, Status = status, Doctors = await doctors,
            Days = [.. Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(from.AddDays).Select(d => new CalendarDay(
                d, [.. byDay[d].OrderBy(a => a.ScheduledAtUtc)], times.FirstOrDefault(t => t.Date == d)))]
        });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        var appointment = await GetAppointmentAsync(id, cancellationToken);
        if (appointment is null) return NotFound();
        var history = await Api().GetFromJsonAsync<IReadOnlyList<AppointmentStatusChangeResponse>>($"/api/appointments/{id}/history", cancellationToken);
        return View(new AppointmentDetailsViewModel(appointment, history ?? []));
    }

    /// <summary>Appointments from before the scheduling rules that overlap. Shown only; nothing changes them.</summary>
    [HttpGet("overlaps")]
    [RequireSession(UserRoles.Admin)]
    public async Task<IActionResult> Overlaps(CancellationToken cancellationToken) =>
        View(await Api().GetFromJsonAsync<AppointmentOverlapReport>("/api/scheduling/overlaps", cancellationToken));

    /// <summary>The free times of a doctor on a day, for the booking and editing forms.</summary>
    [HttpGet("free-times")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public Task<IActionResult> FreeTimes(Guid doctorId, DateOnly date, int? duration, Guid? patientId, Guid? exceptId, CancellationToken cancellationToken) =>
        PassOnAsync($"/api/doctor-schedules/{doctorId}/times" + BuildQueryString(
            ("date", date.ToString("yyyy-MM-dd")), ("duration", duration?.ToString()),
            ("patientId", patientId?.ToString()), ("exceptAppointmentId", exceptId?.ToString())), cancellationToken);

    /// <param name="start">A free time chosen in the calendar, in hospital time.</param>
    /// <param name="followUpOf">The visit that this one follows: same patient and doctor.</param>
    [HttpGet("create")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Create(Guid? patientId, Guid? doctorUserId, DateTime? start, int? minutes, Guid? followUpOf, CancellationToken cancellationToken)
    {
        ModelState.Clear(); // what is missing now is asked for by the form
        var form = new CreateAppointmentForm { PatientId = patientId, DoctorUserId = doctorUserId };
        if (followUpOf is { } id && await GetAppointmentAsync(id, cancellationToken) is { } visit)
        {
            (form.PatientId, form.DoctorUserId, form.Type) = (visit.PatientId, visit.DoctorUserId, AppointmentType.FollowUp);
            form.Reason = string.IsNullOrWhiteSpace(visit.Reason) ? null : $"Follow-up: {visit.Reason}";
        }

        var client = Api();
        if (form.PatientId is not null)
        {
            var picker = await GetPatientPickerAsync(client, form.PatientId, cancellationToken);
            form.PatientSearch = picker.Label;
        }
        if (form.DoctorUserId is null && Role == UserRoles.Doctor) form.DoctorUserId = UserId;
        if (form.DoctorUserId is not null)
        {
            var doctor = (await GetStaffAsync(client, cancellationToken, UserRoles.Doctor)).FirstOrDefault(d => d.Id == form.DoctorUserId);
            (form.DoctorUserId, form.DoctorSearch) = (doctor?.Id, doctor?.Name);
        }

        form.StartsAt = start ?? clock.Today.AddDays(1).ToDateTime(new TimeOnly(9, 0));
        form.EndsAt = form.StartsAt.Value.AddMinutes(minutes is >= 5 and <= 480 ? minutes.Value : rules.DurationMinutes);
        return View(form);
    }

    [HttpPost("create")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Create(CreateAppointmentForm form, CancellationToken cancellationToken)
    {
        if (await SaveAsync(() => Api().PostAsJsonAsync("/api/appointments", form.ToRequest(clock), cancellationToken),
                "Failed to create appointment.", cancellationToken) is not { } saved)
            return View(form);

        TempData["SuccessMessage"] = "Appointment scheduled.";
        return RedirectToAction("Details", new { id = saved.Id });
    }

    /// <summary>Null when the form or the API found something wrong, which is then in the ModelState.</summary>
    private async Task<AppointmentResponse?> SaveAsync(Func<Task<HttpResponseMessage>> send, string fallback, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return null;
        try
        {
            using var response = await send();
            if (response.IsSuccessStatusCode) return await response.Content.ReadFromJsonAsync<AppointmentResponse>(cancellationToken);
            ModelState.AddModelError(string.Empty, await ApiErrorAsync(response, fallback, cancellationToken));
        }
        catch (ArgumentException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
        }
        return null;
    }

    private static string Utc(DateTime utc) => utc.ToString("yyyy-MM-ddTHH:mm:ssZ");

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
            detail = $"Born {p.DateOfBirth.ToString(clock.DateFormat)}"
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
        return View(new EditAppointmentForm
        {
            DoctorUserId = appointment.DoctorUserId,
            DoctorSearch = appointment.DoctorName,
            Version      = appointment.Version,
            StartsAt     = clock.ToLocal(appointment.ScheduledAtUtc),
            EndsAt       = clock.ToLocal(appointment.ScheduledAtUtc).AddMinutes(appointment.DurationMinutes),
            Type         = appointment.Type,
            Reason       = appointment.Reason,
            Notes        = appointment.Notes
        });
    }

    [HttpPost("{id:guid}/edit")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Edit(Guid id, EditAppointmentForm form, CancellationToken cancellationToken)
    {
        if (await SaveAsync(() => Api().PutAsJsonAsync($"/api/appointments/{id}", form.ToRequest(clock), cancellationToken),
                "Failed to update appointment.", cancellationToken) is not null)
        {
            TempData["SuccessMessage"] = "Appointment updated.";
            return RedirectToAction("Details", new { id });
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
    public async Task<IActionResult> RecordVitals(
        Guid id, [FromForm] RecordAppointmentVitalsRequest request, [FromForm] string? returnUrl, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Check the vitals: enter numbers only.";
            return Return(returnUrl, "/appointments");
        }

        using var response = await Api().PostAsJsonAsync($"/api/appointments/{id}/vitals", request, cancellationToken);
        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = "Vitals recorded.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "Failed to record vitals.", cancellationToken);
        return Return(returnUrl, "/appointments");
    }

    /// <summary>Every change of status, cancellation included. The API decides whether it is allowed.</summary>
    [HttpPost("{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, string status, string? reason, string? returnUrl, CancellationToken cancellationToken)
    {
        var client = Api();
        using var response = status == AppointmentStatus.Cancelled
            ? await client.PatchAsJsonAsync($"/api/appointments/{id}/cancel", new CancelAppointmentRequest(reason), cancellationToken)
            : await client.PatchAsJsonAsync($"/api/appointments/{id}/status", new PatchAppointmentStatusRequest(status, reason), cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            TempData["Error"] = await ApiErrorAsync(response, "Failed to update appointment status.", cancellationToken);
            return Return(returnUrl, "/appointments");
        }
        if (status == AppointmentStatus.InProgress)
            return RedirectToAction("Index", "AppointmentOrders", new { id });

        var visit = (await response.Content.ReadFromJsonAsync<AppointmentResponse>(cancellationToken))!;
        TempData["SuccessMessage"] = $"{visit.PatientName}: {AppointmentLifecycle.Label(status).ToLowerInvariant()}."
            + (status == AppointmentStatus.CheckedIn && visit.QueueNumber is { } number ? $" Queue number {number}." : "");
        return Return(returnUrl, "/appointments");
    }
}
