using HospitalMS.API.Infrastructure;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

[ApiController]
[Route("api/prescriptions")]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Pharmacist)]
[RuleErrors]
public sealed class PrescriptionsController(IPrescriptionService prescriptionService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] Guid? patientId,
        [FromQuery] Guid? encounterId,
        [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        var prescriptions = await prescriptionService.GetAllAsync(patientId, encounterId, status, cancellationToken);
        return Ok(prescriptions);
    }

    /// <summary>One page of the list, searched and sorted by the database.</summary>
    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] ListQuery query, CancellationToken cancellationToken) =>
        Ok(await prescriptionService.SearchAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var prescription = await prescriptionService.GetByIdAsync(id, cancellationToken);
        return prescription is null ? NotFound() : Ok(prescription);
    }

    [HttpPost]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Create([FromBody] CreatePrescriptionRequest request, CancellationToken cancellationToken)
    {
        var prescription = await prescriptionService.CreateAsync(
            request with { PrescribedByUserId = User.GetSigner(request.PrescribedByUserId) }, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = prescription.Id }, prescription);
    }

    [HttpGet("{id:guid}/dispensing")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> GetDispensing(Guid id, CancellationToken cancellationToken) =>
        await prescriptionService.GetDispensingAsync(id, cancellationToken) is { } info ? Ok(info) : NotFound();

    [HttpPatch("{id:guid}/dispense")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> Dispense(Guid id, [FromBody] DispensePrescriptionRequest request, CancellationToken cancellationToken) =>
        Ok(await prescriptionService.DispenseAsync(id, request with { DispensedByUserId = User.GetUserId() }, cancellationToken));

    [HttpPatch("{id:guid}/cancel")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var prescription = await prescriptionService.CancelAsync(id, cancellationToken);
            return Ok(prescription);
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }
}
