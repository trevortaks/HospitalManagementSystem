using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

/// <summary>Doctors' weekly hours, time off, and the appointments that no longer fit them.</summary>
[Route("schedules")]
[RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist)]
public sealed class SchedulesController(IHttpClientFactory f, HospitalClock clock, AppointmentPolicy rules) : AppController(f)
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(new SchedulesPage(await Api().GetFromJsonAsync<IReadOnlyList<DoctorScheduleSummary>>("/api/doctor-schedules", cancellationToken) ?? [],
            Role != UserRoles.Nurse));

    /// <summary>Upcoming appointments at times when their doctor is away, to call and reschedule.</summary>
    [HttpGet("affected")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Affected(Guid? doctorUserId, CancellationToken cancellationToken) =>
        View(await GetAffectedAsync(doctorUserId, cancellationToken));

    [HttpGet("{doctorId:guid}")]
    public async Task<IActionResult> Doctor(Guid doctorId, DateOnly? week, CancellationToken cancellationToken)
    {
        var client = Api();
        var overview = (await client.GetFromJsonAsync<DoctorScheduleOverview>($"/api/doctor-schedules/{doctorId}", cancellationToken))!;
        var (monday, sunday) = CalendarViewModel.Range(CalendarViewModel.Week, week is { Year: >= 2000 and <= 2200 } ? week.Value : clock.Today);
        IReadOnlyList<DoctorDayResponse> days = overview.IsActive
            ? await client.GetFromJsonAsync<IReadOnlyList<DoctorDayResponse>>(
                $"/api/doctor-schedules/{doctorId}/days?from={monday:yyyy-MM-dd}&to={sunday:yyyy-MM-dd}", cancellationToken) ?? []
            : [];
        var own = Role == UserRoles.Doctor && UserId == doctorId;
        return View(new DoctorSchedulePage(overview, days, monday,
            Role == UserRoles.Nurse ? [] : await GetAffectedAsync(doctorId, cancellationToken),
            CanEditHours: Role == UserRoles.Admin || own,
            CanEditDates: Role is UserRoles.Admin or UserRoles.Receptionist || own));
    }

    [HttpGet("{doctorId:guid}/edit")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Edit(Guid doctorId, Guid? scheduleId, CancellationToken cancellationToken)
    {
        var overview = (await Api().GetFromJsonAsync<DoctorScheduleOverview>($"/api/doctor-schedules/{doctorId}", cancellationToken))!;
        var schedule = overview.Schedules.FirstOrDefault(s => s.Id == scheduleId);
        if (scheduleId is not null && schedule is null) return NotFound();
        return View(new ScheduleEditPage(doctorId, scheduleId, overview.DoctorName,
            schedule is null ? new ScheduleForm { EffectiveFrom = clock.Today, SlotMinutes = rules.SlotMinutes } : ScheduleForm.From(schedule)));
    }

    [HttpPost("{doctorId:guid}/edit")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Edit(Guid doctorId, Guid? scheduleId, [Bind(Prefix = "Form")] ScheduleForm form, string? doctorName, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var url = $"/api/doctor-schedules/{doctorId}/schedules";
            using var response = scheduleId is null
                ? await Api().PostAsJsonAsync(url, form.ToRequest(), cancellationToken)
                : await Api().PutAsJsonAsync($"{url}/{scheduleId}", form.ToRequest(), cancellationToken);
            if (response.IsSuccessStatusCode) return await DoneAsync(doctorId, "Working hours saved.", cancellationToken);
            ModelState.AddModelError(string.Empty, await ApiErrorAsync(response, "The working hours could not be saved.", cancellationToken));
        }
        return View(new ScheduleEditPage(doctorId, scheduleId, doctorName ?? "Doctor", form));
    }

    [HttpPost("{doctorId:guid}/date-changes")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> AddDateChange(Guid doctorId, AddDateChangeRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || request.StartDate == default)
        {
            TempData["Error"] = "Enter a valid first day and times.";
            return RedirectToAction(nameof(Doctor), new { doctorId });
        }
        using var response = await Api().PostAsJsonAsync($"/api/doctor-schedules/{doctorId}/date-changes", request, cancellationToken);
        if (response.IsSuccessStatusCode) return await DoneAsync(doctorId, "Dates saved.", cancellationToken);
        TempData["Error"] = await ApiErrorAsync(response, "The dates could not be saved.", cancellationToken);
        return RedirectToAction(nameof(Doctor), new { doctorId });
    }

    [HttpPost("{doctorId:guid}/date-changes/{id:guid}/remove")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> RemoveDateChange(Guid doctorId, Guid id, CancellationToken cancellationToken)
    {
        using var response = await Api().DeleteAsync($"/api/doctor-schedules/{doctorId}/date-changes/{id}", cancellationToken);
        if (response.IsSuccessStatusCode) return await DoneAsync(doctorId, "Dates removed.", cancellationToken);
        TempData["Error"] = await ApiErrorAsync(response, "The dates could not be removed.", cancellationToken);
        return RedirectToAction(nameof(Doctor), new { doctorId });
    }

    /// <summary>Says at once how many appointments no longer fit, so that someone calls those patients.</summary>
    private async Task<IActionResult> DoneAsync(Guid doctorId, string done, CancellationToken cancellationToken)
    {
        var affected = (await GetAffectedAsync(doctorId, cancellationToken)).Count;
        TempData["SuccessMessage"] = affected == 0 ? done
            : $"{done} {affected} upcoming appointment{(affected == 1 ? " does" : "s do")} not fit the doctor's hours. Nothing was cancelled; see the list below.";
        return RedirectToAction(nameof(Doctor), new { doctorId });
    }

    private async Task<IReadOnlyList<AffectedAppointment>> GetAffectedAsync(Guid? doctorId, CancellationToken cancellationToken) =>
        await Api().GetFromJsonAsync<IReadOnlyList<AffectedAppointment>>(
            $"/api/doctor-schedules/affected{BuildQueryString(("doctorUserId", doctorId?.ToString()))}", cancellationToken) ?? [];
}
