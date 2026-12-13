using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers.Api;

[ApiController]
[Route("api/lab-orders")]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.LabTechnician)]
public sealed class LabOrdersApiController(ILabService labService) : ControllerBase
{
    /// <summary>One page (default 50, max 200); totals and links are in the X-Total-Count and Link headers.</summary>
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] Guid? patientId,
        [FromQuery] Guid? encounterId,
        [FromQuery] string? status,
        [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken cancellationToken)
    {
        return this.OkPaged(await labService.GetOrdersPageAsync(patientId, encounterId, status, PagingHeaders.ApiPage(page, pageSize), cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var order = await labService.GetOrderByIdAsync(id, cancellationToken);
        return order is null ? NotFound() : Ok(order);
    }

    [HttpPost]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Create([FromBody] CreateLabOrderRequest request, CancellationToken cancellationToken)
    {
        var order = await labService.CreateOrderAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = order.Id }, order);
    }

    [HttpPatch("{id:guid}/collect")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.LabTechnician, UserRoles.Nurse)]
    public async Task<IActionResult> Collect(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var order = await labService.CollectOrderAsync(id, cancellationToken);
            return Ok(order);
        }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPatch("{id:guid}/cancel")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var order = await labService.CancelOrderAsync(id, cancellationToken);
            return Ok(order);
        }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPost("{id:guid}/results")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.LabTechnician, UserRoles.Radiologist)]
    public async Task<IActionResult> AddResult(Guid id, [FromBody] AddLabResultRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var order = await labService.AddResultAsync(id, request, cancellationToken);
            return Ok(order);
        }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }
}
