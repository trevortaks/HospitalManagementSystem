using HospitalMS.API.Infrastructure;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

[ApiController]
[Route("api/portal")]
[RoleBasedAuth(UserRoles.Patient, UserRoles.Admin)]
public sealed class PortalController(IPortalService portalService, IPatientLinkService linkService) : ControllerBase
{
    private const string NotLinked = "No patient record linked to this account.";

    /// <summary>The account's latest request to be linked to a patient record; 204 when it never asked.</summary>
    [HttpGet("link-request")]
    [RoleBasedAuth(UserRoles.Patient)]
    public async Task<IActionResult> GetLinkRequest(CancellationToken cancellationToken) =>
        Ok(await linkService.GetMineAsync(User.GetUserId(), cancellationToken));

    [HttpPost("link-request")]
    [RoleBasedAuth(UserRoles.Patient)]
    public async Task<IActionResult> SubmitLinkRequest([FromBody] SubmitPatientLinkRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await linkService.SubmitAsync(User.GetUserId(), request, cancellationToken)); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpDelete("link-request")]
    [RoleBasedAuth(UserRoles.Patient)]
    public async Task<IActionResult> WithdrawLinkRequest(CancellationToken cancellationToken) =>
        await linkService.WithdrawAsync(User.GetUserId(), cancellationToken) ? NoContent() : NotFound();

    [HttpGet("doctors")]
    public async Task<IActionResult> GetDoctors(CancellationToken cancellationToken) =>
        Ok(await portalService.GetDoctorsAsync(cancellationToken));

    /// <summary>Free times only: nothing about other patients or why a time is missing.</summary>
    [HttpGet("doctors/{doctorId:guid}/times")]
    public Task<IActionResult> GetAvailableTimes(
        Guid doctorId, [FromQuery] DateOnly date, [FromQuery] int? duration, [FromQuery] Guid? exceptAppointmentId, CancellationToken cancellationToken) =>
        AnswerAsync(() => portalService.GetAvailableTimesAsync(User.GetUserId(), doctorId, date, duration, exceptAppointmentId, cancellationToken));

    [HttpGet("doctors/{doctorId:guid}/days")]
    public Task<IActionResult> GetAvailableDays(
        Guid doctorId, [FromQuery] DateOnly from, [FromQuery] int? duration, [FromQuery] Guid? exceptAppointmentId,
        CancellationToken cancellationToken, [FromQuery] int days = 14) =>
        AnswerAsync(() => portalService.GetAvailableDaysAsync(User.GetUserId(), doctorId, from, days, duration, exceptAppointmentId, cancellationToken));

    private async Task<IActionResult> AnswerAsync<T>(Func<Task<T?>> get) where T : class
    {
        try { return await get() is { } answer ? Ok(answer) : NotFound(new { message = NotLinked }); }
        catch (KeyNotFoundException) { return NotFound(new { message = "The doctor or appointment was not found." }); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("dashboard")]
    public async Task<IActionResult> GetDashboard(CancellationToken cancellationToken)
    {
        var dashboard = await portalService.GetDashboardAsync(User.GetUserId(), cancellationToken);
        return dashboard is null ? NotFound(new { message = NotLinked }) : Ok(dashboard);
    }

    [HttpGet("profile")]
    public async Task<IActionResult> GetProfile(CancellationToken cancellationToken)
    {
        var profile = await portalService.GetProfileAsync(User.GetUserId(), cancellationToken);
        return profile is null ? NotFound(new { message = NotLinked }) : Ok(profile);
    }

    [HttpPatch("profile")]
    public async Task<IActionResult> UpdateProfile(
        [FromBody] UpdatePortalProfileRequest request,
        CancellationToken cancellationToken)
    {
        var profile = await portalService.UpdateProfileAsync(User.GetUserId(), request, cancellationToken);
        return profile is null ? NotFound(new { message = NotLinked }) : Ok(profile);
    }

    [HttpGet("appointments")]
    public async Task<IActionResult> GetAppointments(CancellationToken cancellationToken)
    {
        var appointments = await portalService.GetAppointmentsAsync(User.GetUserId(), cancellationToken);
        return appointments is null ? NotFound(new { message = NotLinked }) : Ok(appointments);
    }

    [HttpPost("appointments")]
    public async Task<IActionResult> BookAppointment(
        [FromBody] BookPortalAppointmentRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var id = await portalService.BookAppointmentAsync(User.GetUserId(), request, cancellationToken);
            return id is null ? NotFound(new { message = NotLinked }) : Ok(new { id });
        }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPost("appointments/{id:guid}/cancel")]
    public Task<IActionResult> CancelAppointment(
        Guid id, [FromBody] CancelPortalAppointmentRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(() => portalService.CancelAppointmentAsync(User.GetUserId(), id, request.Reason, cancellationToken));

    [HttpPost("appointments/{id:guid}/reschedule")]
    public Task<IActionResult> RescheduleAppointment(
        Guid id, [FromBody] ReschedulePortalAppointmentRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(() => portalService.RescheduleAppointmentAsync(User.GetUserId(), id, request.ScheduledAtUtc, cancellationToken));

    private async Task<IActionResult> ChangeAsync(Func<Task> change)
    {
        try { await change(); return NoContent(); }
        catch (KeyNotFoundException) { return NotFound(new { message = "Appointment not found." }); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpGet("encounters")]
    public async Task<IActionResult> GetEncounters(CancellationToken cancellationToken)
    {
        var encounters = await portalService.GetEncountersAsync(User.GetUserId(), cancellationToken);
        return encounters is null ? NotFound(new { message = NotLinked }) : Ok(encounters);
    }

    [HttpGet("prescriptions")]
    public async Task<IActionResult> GetPrescriptions(CancellationToken cancellationToken)
    {
        var prescriptions = await portalService.GetPrescriptionsAsync(User.GetUserId(), cancellationToken);
        return prescriptions is null ? NotFound(new { message = NotLinked }) : Ok(prescriptions);
    }

    [HttpPost("session")]
    public async Task<IActionResult> LogSession(
        [FromBody] LogPortalSessionRequest request,
        CancellationToken cancellationToken)
    {
        await portalService.LogSessionAsync(User.GetUserId(), request, cancellationToken);
        return NoContent();
    }
}
