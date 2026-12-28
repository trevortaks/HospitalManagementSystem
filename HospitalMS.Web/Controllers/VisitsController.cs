using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence.Entities;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

/// <summary>The day of an outpatient clinic: reception, triage and the doctors' queues.</summary>
public sealed class VisitsController(IHttpClientFactory f, HospitalClock clock) : AppController(f)
{
    [HttpGet("reception")]
    [RequireSession(UserRoles.Admin, UserRoles.Receptionist)]
    public async Task<IActionResult> Reception(DateOnly? date, Guid? doctorUserId, string? text, Guid? walkIn, CancellationToken cancellationToken)
    {
        var client = Api();
        var day = GetDayAsync(client, date, doctorUserId, text, cancellationToken);
        var patient = GetPatientPickerAsync(client, walkIn, cancellationToken);
        return View(new ReceptionPage(await day, await patient));
    }

    [HttpPost("reception/walk-in")]
    [RequireSession(UserRoles.Admin, UserRoles.Receptionist)]
    public async Task<IActionResult> WalkIn(WalkInForm form, CancellationToken cancellationToken)
    {
        if (form.PatientId is null || form.DoctorUserId is null)
        {
            TempData["Error"] = "Choose a patient and a doctor.";
            return RedirectToAction(nameof(Reception), new { walkIn = form.PatientId });
        }

        using var response = await Api().PostAsJsonAsync("/api/appointments/walk-in",
            new RegisterWalkInRequest(form.PatientId.Value, form.DoctorUserId.Value, null, form.Type, form.Reason), cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            TempData["Error"] = await ApiErrorAsync(response, "The walk-in could not be registered.", cancellationToken);
            return RedirectToAction(nameof(Reception), new { walkIn = form.PatientId });
        }

        var visit = (await response.Content.ReadFromJsonAsync<AppointmentResponse>(cancellationToken))!;
        TempData["SuccessMessage"] = $"{visit.PatientName} is checked in for {visit.DoctorName} at {clock.ToLocal(visit.ScheduledAtUtc).ToString(clock.TimeFormat)}. Queue number {visit.QueueNumber}.";
        return RedirectToAction(nameof(Reception));
    }

    [HttpGet("triage")]
    [RequireSession(UserRoles.Admin, UserRoles.Nurse)]
    public async Task<IActionResult> Triage(Guid? doctorUserId, string? text, CancellationToken cancellationToken) =>
        View(await GetDayAsync(Api(), null, doctorUserId, text, cancellationToken));

    /// <summary>A doctor sees their own patients; an administrator chooses a doctor.</summary>
    [HttpGet("doctor-queue")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> DoctorQueue(DateOnly? date, Guid? doctorUserId, CancellationToken cancellationToken)
    {
        var client = Api();
        var doctorId = Role == UserRoles.Doctor ? UserId : doctorUserId;
        var day = await GetDayAsync(client, date, doctorId, null, cancellationToken);
        if (doctorId is null) return View(new DoctorQueuePage(day, null, null, []));

        var results = client.GetFromJsonAsync<ResultWorklist>(
            $"/api/results?state={ResultState.AwaitingReview}&orderedByUserId={doctorId}&pageSize=5", cancellationToken);
        var followUps = client.GetFromJsonAsync<PagedResult<AppointmentResponse>>("/api/appointments/search" + BuildQueryString(
            ("DoctorUserId", doctorId.ToString()), ("Type", AppointmentType.FollowUp), ("OldestFirst", "true"),
            ("FromUtc", clock.Day(clock.Today.AddDays(1)).FromUtc.ToString("yyyy-MM-ddTHH:mm:ssZ")), ("pageSize", "10")), cancellationToken);
        return View(new DoctorQueuePage(day, day.Doctors.FirstOrDefault(d => d.Id == doctorId), await results,
            [.. (await followUps)!.Items.Where(a => a.Status is AppointmentStatus.Scheduled or AppointmentStatus.Confirmed)]));
    }

    private async Task<BoardPage> GetDayAsync(
        HttpClient client, DateOnly? date, Guid? doctorId, string? text, CancellationToken cancellationToken)
    {
        if (date is { Year: < 2000 or > 2200 }) date = null;
        var board = client.GetFromJsonAsync<VisitBoard>("/api/visits" + BuildQueryString(
            ("date", date?.ToString("yyyy-MM-dd")), ("doctorUserId", doctorId?.ToString()), ("text", text)), cancellationToken);
        var doctors = GetStaffAsync(client, cancellationToken, UserRoles.Doctor);
        return new BoardPage((await board)!, await doctors, doctorId, text);
    }
}
