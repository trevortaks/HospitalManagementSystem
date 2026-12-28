using HospitalMS.API.Infrastructure;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>Stock that needs someone's attention: shortages to correct and batches that expire.</summary>
[ApiController]
[Route("api/inventory")]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
[RuleErrors]
public sealed class StockChecksController(IInventoryService inventoryService) : ControllerBase
{
    [HttpGet("shortages")]
    public async Task<IActionResult> GetShortages([FromQuery] bool resolved, CancellationToken cancellationToken) =>
        Ok(await inventoryService.GetShortagesAsync(resolved, cancellationToken));

    [HttpPost("shortages/{id:guid}/resolve")]
    public async Task<IActionResult> Resolve(Guid id, [FromBody] ResolveShortageRequest request, CancellationToken cancellationToken)
    {
        await inventoryService.ResolveShortageAsync(id, request, User.GetUserId(), cancellationToken);
        return NoContent();
    }

    [HttpGet("expiring")]
    public async Task<IActionResult> GetExpiring([FromQuery] int days = 90, CancellationToken cancellationToken = default) =>
        Ok(await inventoryService.GetExpiringAsync(days, cancellationToken));
}
