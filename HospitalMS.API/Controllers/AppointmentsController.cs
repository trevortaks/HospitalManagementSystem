using System.Security.Claims;
using HospitalMS.API.Infrastructure;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

[ApiController]
[Route("api/appointments")]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist)]
[RuleErrors]
public sealed class AppointmentsController(IAppointmentService appointmentService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] Guid? patientId,
        [FromQuery] Guid? doctorUserId,
        [FromQuery] string? status,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        CancellationToken cancellationToken)
    {
        var appointments = await appointmentService.GetAllAsync(
            patientId, doctorUserId, status, ToUtc(fromUtc), ToUtc(toUtc), cancellationToken);
        return Ok(appointments);
    }

    /// <summary>One page of the list, the latest first.</summary>
    [HttpGet("search")]
    public async Task<IActionResult> Search(
        [FromQuery] AppointmentSearch search, CancellationToken cancellationToken, [FromQuery] int page = 1, [FromQuery] int pageSize = 25) =>
        Ok(await appointmentService.SearchAsync(
            search with { FromUtc = ToUtc(search.FromUtc), ToUtc = ToUtc(search.ToUtc) }, page, pageSize, cancellationToken));

    /// <summary>A date in a query string is read in the server's own zone; bring it back.</summary>
    private static DateTime? ToUtc(DateTime? value) => value?.Kind switch
    {
        DateTimeKind.Local => value.Value.ToUniversalTime(),
        DateTimeKind.Unspecified => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc),
        _ => value
    };

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var appointment = await appointmentService.GetByIdAsync(id, cancellationToken);
        return appointment is null ? NotFound() : Ok(appointment);
    }

    [HttpPost]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Create([FromBody] CreateAppointmentRequest request, CancellationToken cancellationToken)
    {
        var appointment = await appointmentService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = appointment.Id }, appointment);
    }

    [HttpPut("{id:guid}")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateAppointmentRequest request, CancellationToken cancellationToken)
    {
        var appointment = await appointmentService.UpdateAsync(id, request, cancellationToken);
        return Ok(appointment);
    }

    [HttpPatch("{id:guid}/cancel")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelAppointmentRequest request, CancellationToken cancellationToken)
    {
        var appointment = await appointmentService.CancelAsync(id, request, cancellationToken);
        return Ok(appointment);
    }

    /// <summary>Which role may make which change is decided in <see cref="AppointmentLifecycle"/>.</summary>
    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> PatchStatus(Guid id, [FromBody] PatchAppointmentStatusRequest request, CancellationToken cancellationToken) =>
        Ok(await appointmentService.PatchStatusAsync(id, request, cancellationToken));

    [HttpGet("{id:guid}/history")]
    public async Task<IActionResult> GetHistory(Guid id, CancellationToken cancellationToken) =>
        await appointmentService.GetHistoryAsync(id, cancellationToken) is { } history ? Ok(history) : NotFound();

    [HttpPost("walk-in")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Receptionist, UserRoles.Nurse)]
    public async Task<IActionResult> RegisterWalkIn([FromBody] RegisterWalkInRequest request, CancellationToken cancellationToken) =>
        Ok(await appointmentService.RegisterWalkInAsync(request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await appointmentService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/vitals")]
    public async Task<IActionResult> GetVitals(Guid id, CancellationToken cancellationToken)
    {
        var vitals = await appointmentService.GetVitalsAsync(id, cancellationToken);
        return vitals is null ? NotFound() : Ok(vitals);
    }

    [HttpPost("{id:guid}/vitals")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Nurse, UserRoles.Doctor)]
    public async Task<IActionResult> RecordVitals(Guid id, [FromBody] RecordAppointmentVitalsRequest request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (!Guid.TryParse(userId, out var recordedByUserId))
            return Unauthorized();

        var vitals = await appointmentService.RecordVitalsAsync(id, recordedByUserId, request, cancellationToken);
        return Ok(vitals);
    }
}
