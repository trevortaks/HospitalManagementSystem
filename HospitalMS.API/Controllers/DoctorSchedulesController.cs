using HospitalMS.API.Infrastructure;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>Doctors' hours and free times. Who may change what is decided in <see cref="DoctorScheduleService"/>.</summary>
[ApiController]
[Route("api/doctor-schedules")]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist)]
[RuleErrors]
public sealed class DoctorSchedulesController(IDoctorScheduleService schedules, IAvailabilityService availability) : ControllerBase
{
    private const string MayChange = $"{UserRoles.Admin},{UserRoles.Doctor},{UserRoles.Receptionist}";

    [HttpGet]
    public async Task<IActionResult> GetSummaries(CancellationToken cancellationToken) =>
        Ok(await schedules.GetSummariesAsync(cancellationToken));

    [HttpGet("affected")]
    [RoleBasedAuth(MayChange)]
    public async Task<IActionResult> GetAffected([FromQuery] Guid? doctorUserId, CancellationToken cancellationToken) =>
        Ok(await schedules.GetAffectedAsync(doctorUserId, cancellationToken));

    [HttpGet("{doctorUserId:guid}")]
    public async Task<IActionResult> Get(Guid doctorUserId, CancellationToken cancellationToken) =>
        Ok(await schedules.GetAsync(doctorUserId, cancellationToken));

    [HttpPost("{doctorUserId:guid}/schedules")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Create(Guid doctorUserId, [FromBody] SaveDoctorScheduleRequest request, CancellationToken cancellationToken) =>
        Ok(await schedules.SaveAsync(doctorUserId, null, request, cancellationToken));

    [HttpPut("{doctorUserId:guid}/schedules/{id:guid}")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Update(
        Guid doctorUserId, Guid id, [FromBody] SaveDoctorScheduleRequest request, CancellationToken cancellationToken) =>
        Ok(await schedules.SaveAsync(doctorUserId, id, request, cancellationToken));

    [HttpPost("{doctorUserId:guid}/date-changes")]
    [RoleBasedAuth(MayChange)]
    public async Task<IActionResult> AddDateChange(Guid doctorUserId, [FromBody] AddDateChangeRequest request, CancellationToken cancellationToken) =>
        Ok(new { id = await schedules.AddDateChangeAsync(doctorUserId, request, cancellationToken) });

    [HttpDelete("{doctorUserId:guid}/date-changes/{id:guid}")]
    [RoleBasedAuth(MayChange)]
    public async Task<IActionResult> RemoveDateChange(Guid doctorUserId, Guid id, CancellationToken cancellationToken)
    {
        await schedules.RemoveDateChangeAsync(doctorUserId, id, cancellationToken);
        return NoContent();
    }

    /// <summary>The free times of one day, for a booking by staff.</summary>
    [HttpGet("{doctorUserId:guid}/times")]
    public async Task<IActionResult> GetTimes(
        Guid doctorUserId, [FromQuery] DateOnly date, [FromQuery] int? duration, [FromQuery] Guid? patientId,
        [FromQuery] Guid? exceptAppointmentId, CancellationToken cancellationToken) =>
        Ok(await availability.GetDayAsync(
            new AvailabilityQuery(doctorUserId, duration, patientId, exceptAppointmentId), date, SchedulingPolicy.Staff, cancellationToken));

    /// <summary>Free and unavailable parts of up to six weeks, for the calendar.</summary>
    [HttpGet("{doctorUserId:guid}/days")]
    public async Task<IActionResult> GetDays(
        Guid doctorUserId, [FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken cancellationToken) =>
        Ok(await availability.GetDoctorDaysAsync(doctorUserId, from, to, cancellationToken));
}
