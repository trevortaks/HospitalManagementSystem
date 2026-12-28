using HospitalMS.API.Infrastructure;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>What is charged automatically, set by Admins, and the charges accounts still have to decide on.</summary>
[ApiController]
[Route("api/automatic-charges")]
[RoleBasedAuth(UserRoles.Admin, UserRoles.AccountsManager)]
[RuleErrors]
public sealed class AutomaticChargesController(IVisitChargeService charges) : ControllerBase
{
    [HttpGet("prices/{source}")]
    public async Task<IActionResult> GetPrices(string source, [FromQuery] string? text, [FromQuery] int page = 1, CancellationToken cancellationToken = default) =>
        Ok(await charges.GetPricesAsync(source, text, page, cancellationToken));

    [HttpPut("prices/{source}")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> SetPrices(string source, [FromBody] IReadOnlyList<AutomaticPriceChange> changes, CancellationToken cancellationToken)
    {
        await charges.SetPricesAsync(source, changes, cancellationToken);
        return NoContent();
    }

    [HttpGet("open")]
    public async Task<IActionResult> GetOpen(CancellationToken cancellationToken) => Ok(await charges.GetOpenAsync(cancellationToken));

    [HttpPost("open/{id:guid}/bill")]
    public async Task<IActionResult> Bill(Guid id, CancellationToken cancellationToken) =>
        Ok(new { invoiceId = await charges.BillAsync(id, User.GetUserId(), cancellationToken) });

    [HttpPost("open/{id:guid}/dismiss")]
    public async Task<IActionResult> Dismiss(Guid id, CancellationToken cancellationToken)
    {
        await charges.DismissAsync(id, cancellationToken);
        return NoContent();
    }
}
