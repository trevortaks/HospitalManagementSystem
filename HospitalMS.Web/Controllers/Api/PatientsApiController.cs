using System.Security.Claims;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers.Api;

[ApiController]
[Route("api/patients")]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist)]
public sealed class PatientsApiController(IPatientService patientService) : ControllerBase
{
    /// <summary>
    /// One page of active patients by name (default 50, max 200; totals in X-Total-Count/Link).
    /// <c>?q=</c> searches name, MRN, email and phone; <c>?archived=true</c> lists archived ones (Admin only).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] bool archived,
        [FromQuery(Name = "q")] string? search,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        if (archived && !User.IsInRole(UserRoles.Admin))
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Only an Admin can list archived patients." });

        return this.OkPaged(await patientService.GetPageAsync(
            archived, search, PagingHeaders.ApiPage(page, pageSize), cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var patient = await patientService.GetByIdAsync(id, cancellationToken);
        return patient is null ? NotFound() : Ok(patient);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreatePatientRequest request,
        CancellationToken cancellationToken)
    {
        var patient = await patientService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = patient.Id }, patient);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdatePatientRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var patient = await patientService.UpdateAsync(id, request, cancellationToken);
            return Ok(patient);
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    /// <summary>
    /// Archives the patient: records are never hard-deleted. Kept on DELETE for existing clients.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        Ok(await patientService.ArchiveAsync(id, CurrentUserId(), cancellationToken));

    [HttpPost("{id:guid}/archive")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> Archive(Guid id, CancellationToken cancellationToken) =>
        Ok(await patientService.ArchiveAsync(id, CurrentUserId(), cancellationToken));

    [HttpPost("{id:guid}/restore")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> Restore(Guid id, CancellationToken cancellationToken) =>
        Ok(await patientService.RestoreAsync(id, cancellationToken));

    private Guid? CurrentUserId() =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
}
