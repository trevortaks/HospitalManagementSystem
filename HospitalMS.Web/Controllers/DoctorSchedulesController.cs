using HospitalMS.Business;
using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

/// <summary>A doctor's weekly hours and time off. The API lets only an admin or the doctor in person change them.</summary>
[Route("doctors/{doctorId:guid}/schedule")]
[RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist)]
public sealed class DoctorSchedulesController(IHttpClientFactory f, HospitalTime time) : AppController(f)
{
    [HttpGet]
    public Task<IActionResult> Index(Guid doctorId, CancellationToken cancellationToken) =>
        ShowAsync(doctorId, null, cancellationToken);

    [HttpPost("hours")]
    public async Task<IActionResult> SaveHours(Guid doctorId, List<ShiftForm> shifts, CancellationToken cancellationToken)
    {
        var filled = shifts.Where(s => s.Start is not null || s.End is not null).ToList();
        if (!ModelState.IsValid || filled.Any(s => s.Start is null || s.End is null))
        {
            ModelState.AddModelError(string.Empty, "Enter both a start and an end for each shift, or leave both empty.");
            return await ShowAsync(doctorId, shifts, cancellationToken);
        }

        var response = await Api().PutAsJsonAsync($"/api/doctors/{doctorId}/working-hours",
            new SetWorkingHoursRequest([.. filled.Select(s => new WorkingHours(s.Day, s.Start!.Value, s.End!.Value))]), cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, await ApiErrorAsync(response, "The hours could not be saved.", cancellationToken));
            return await ShowAsync(doctorId, shifts, cancellationToken);
        }

        TempData["SuccessMessage"] = "Working hours saved.";
        return RedirectToAction(nameof(Index), new { doctorId });
    }

    [HttpPost("time-off")]
    public async Task<IActionResult> AddTimeOff(Guid doctorId, DateTime? startsAt, DateTime? endsAt, string? reason, CancellationToken cancellationToken)
    {
        if (startsAt is null || endsAt is null)
        {
            TempData["Error"] = "Enter a start and an end.";
            return RedirectToAction(nameof(Index), new { doctorId });
        }

        var response = await Api().PostAsJsonAsync($"/api/doctors/{doctorId}/time-off",
            new AddTimeOffRequest(time.ToUtc(startsAt.Value), time.ToUtc(endsAt.Value), reason), cancellationToken);
        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = "Time off added.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "The time off could not be saved.", cancellationToken);
        return RedirectToAction(nameof(Index), new { doctorId });
    }

    [HttpPost("time-off/{id:guid}/remove")]
    public async Task<IActionResult> RemoveTimeOff(Guid doctorId, Guid id, CancellationToken cancellationToken)
    {
        var response = await Api().DeleteAsync($"/api/doctors/{doctorId}/time-off/{id}", cancellationToken);
        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = "Time off removed.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "The time off could not be removed.", cancellationToken);
        return RedirectToAction(nameof(Index), new { doctorId });
    }

    private async Task<IActionResult> ShowAsync(Guid doctorId, List<ShiftForm>? shifts, CancellationToken cancellationToken)
    {
        var schedule = await GetIfFoundAsync<DoctorScheduleResponse>(Api(), $"/api/doctors/{doctorId}/schedule", cancellationToken);
        if (schedule is null) return NotFound();

        var canEdit = HttpContext.Session.GetString("role") == UserRoles.Admin
            || HttpContext.Session.GetString("userId") == doctorId.ToString();
        return View("Index", new DoctorScheduleViewModel(schedule, shifts ?? ShiftForm.For(schedule.Hours), canEdit));
    }
}
