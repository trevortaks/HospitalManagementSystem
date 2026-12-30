using HospitalMS.API.Infrastructure;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>What medical aids pay for which code. Accounts look things up; an Admin changes them.</summary>
[ApiController]
[Route("api/tariffs")]
[RoleBasedAuth(UserRoles.Admin, UserRoles.AccountsManager)]
[RuleErrors]
public sealed class TariffsController(ITariffService tariffs) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) => Ok(await tariffs.GetSchedulesAsync(cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        await tariffs.GetScheduleAsync(id, cancellationToken) is { } schedule ? Ok(schedule) : NotFound();

    [HttpGet("{id:guid}/items")]
    public async Task<IActionResult> Search(Guid id, [FromQuery] string? section, [FromQuery] ListQuery query, CancellationToken cancellationToken) =>
        Ok(await tariffs.SearchItemsAsync(id, section, query, cancellationToken));

    [HttpPost]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> Create([FromBody] SaveTariffScheduleRequest request, CancellationToken cancellationToken) =>
        Ok(await tariffs.CreateScheduleAsync(request, cancellationToken));

    [HttpPut("{id:guid}")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> Update(Guid id, [FromBody] SaveTariffScheduleRequest request, CancellationToken cancellationToken) =>
        Ok(await tariffs.UpdateScheduleAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await tariffs.DeleteScheduleAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>The file travels inside the request as base64, which makes it a third larger.</summary>
    [HttpPost("{id:guid}/import")]
    [RoleBasedAuth(UserRoles.Admin)]
    [RequestSizeLimit(TariffService.MaxFileBytes * 3 / 2)]
    public async Task<IActionResult> Import(Guid id, [FromBody] ImportTariffRequest request, CancellationToken cancellationToken) =>
        Ok(await tariffs.ImportAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/charge-items")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> AddChargeItems(Guid id, [FromBody] AddTariffChargesRequest request, CancellationToken cancellationToken) =>
        Ok(await tariffs.AddChargeItemsAsync(id, request, cancellationToken));
}
