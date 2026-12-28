using HospitalMS.API.Infrastructure;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>Settings of the hospital that an Admin changes while the application runs.</summary>
[ApiController]
[Route("api/settings")]
[RoleBasedAuth(UserRoles.Admin)]
[RuleErrors]
public sealed class SettingsController(IHospitalSettingsService settings) : ControllerBase
{
    [HttpGet("time-zone")]
    public async Task<IActionResult> GetTimeZone(CancellationToken cancellationToken) =>
        Ok(await settings.GetTimeZoneAsync(cancellationToken));

    [HttpPut("time-zone")]
    public async Task<IActionResult> SetTimeZone([FromBody] UpdateTimeZoneRequest request, CancellationToken cancellationToken) =>
        Ok(await settings.SetTimeZoneAsync(request, cancellationToken));
}
