using HospitalMS.API.Infrastructure;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>The front desk decides which medical record a patient's sign-in may see.</summary>
[ApiController]
[Route("api/patient-link-requests")]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Receptionist)]
public sealed class PatientLinkRequestsController(IPatientLinkService linkService) : ControllerBase
{
    [HttpGet("pending")]
    public async Task<IActionResult> GetPending(CancellationToken cancellationToken) =>
        Ok(await linkService.GetPendingAsync(cancellationToken));

    [HttpGet("reviewed")]
    public async Task<IActionResult> GetReviewed(CancellationToken cancellationToken) =>
        Ok(await linkService.GetRecentlyReviewedAsync(cancellationToken));

    [HttpPost("{id:guid}/approve")]
    public Task<IActionResult> Approve(Guid id, [FromBody] ApprovePatientLinkRequest request, CancellationToken cancellationToken) =>
        DecideAsync(() => linkService.ApproveAsync(id, User.GetUserId(), request, cancellationToken));

    [HttpPost("{id:guid}/reject")]
    public Task<IActionResult> Reject(Guid id, [FromBody] PatientLinkReasonRequest request, CancellationToken cancellationToken) =>
        DecideAsync(() => linkService.RejectAsync(id, User.GetUserId(), request.Reason, cancellationToken));

    [HttpPost("{id:guid}/revoke")]
    [RoleBasedAuth(UserRoles.Admin)]
    public Task<IActionResult> Revoke(Guid id, [FromBody] PatientLinkReasonRequest request, CancellationToken cancellationToken) =>
        DecideAsync(() => linkService.RevokeAsync(id, User.GetUserId(), request.Reason, cancellationToken));

    private async Task<IActionResult> DecideAsync(Func<Task> decide)
    {
        try { await decide(); return NoContent(); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }
}
