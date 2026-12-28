using HospitalMS.API.Infrastructure;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>Doctors' hours and free times. Staff who book can read them; an admin, or the doctor in person, changes them.</summary>
[ApiController]
[Route("api/doctors/{doctorId:guid}")]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist)]
public sealed class DoctorSchedulesController(IDoctorScheduleService schedules) : ControllerBase
{
    [HttpGet("schedule")]
    public async Task<IActionResult> Get(Guid doctorId, CancellationToken cancellationToken) =>
        await schedules.GetAsync(doctorId, cancellationToken) is { } schedule ? Ok(schedule) : NotFound();

    [HttpGet("availability")]
    public async Task<IActionResult> GetAvailability(
        Guid doctorId, [FromQuery] DateOnly from, CancellationToken cancellationToken, [FromQuery] int days = 1,
        [FromQuery] int durationMinutes = 30, [FromQuery] Guid? patientId = null, [FromQuery] Guid? movingAppointmentId = null)
    {
        try
        {
            var availability = await schedules.GetAvailabilityAsync(
                doctorId, from, days, durationMinutes, patientId, movingAppointmentId, cancellationToken);
            return availability is null ? NotFound() : Ok(availability);
        }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPut("working-hours")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public Task<IActionResult> SetWorkingHours(
        Guid doctorId, [FromBody] SetWorkingHoursRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(doctorId, async () =>
        {
            await schedules.SetWorkingHoursAsync(doctorId, request, cancellationToken);
            return NoContent();
        });

    [HttpPost("time-off")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public Task<IActionResult> AddTimeOff(Guid doctorId, [FromBody] AddTimeOffRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(doctorId, async () =>
            Ok(new { id = await schedules.AddTimeOffAsync(doctorId, User.GetUserId(), request, cancellationToken) }));

    [HttpDelete("time-off/{id:guid}")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public Task<IActionResult> RemoveTimeOff(Guid doctorId, Guid id, CancellationToken cancellationToken) =>
        ChangeAsync(doctorId, async () =>
            await schedules.RemoveTimeOffAsync(doctorId, id, cancellationToken) ? NoContent() : NotFound());

    private async Task<IActionResult> ChangeAsync(Guid doctorId, Func<Task<IActionResult>> change)
    {
        if (!User.IsInRole(UserRoles.Admin) && User.GetUserId() != doctorId) return Forbid();
        try { return await change(); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }
}
