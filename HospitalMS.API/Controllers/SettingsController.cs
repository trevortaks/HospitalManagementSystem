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

    [HttpGet("profile")]
    public async Task<IActionResult> GetProfile(CancellationToken cancellationToken) =>
        Ok(await settings.GetProfileAsync(cancellationToken));

    /// <summary>The logo travels inside the request, so that the details and the logo are saved together or not at all.</summary>
    [HttpPut("profile")]
    [RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<IActionResult> SetProfile([FromBody] UpdateHospitalProfileRequest request, CancellationToken cancellationToken) =>
        Ok(await settings.SetProfileAsync(request, cancellationToken));

    [HttpGet("appointments")]
    public async Task<IActionResult> GetAppointmentPolicy(CancellationToken cancellationToken) =>
        Ok(await settings.GetAppointmentPolicyAsync(cancellationToken));

    [HttpPut("appointments")]
    public async Task<IActionResult> SetAppointmentPolicy([FromBody] UpdateAppointmentPolicyRequest request, CancellationToken cancellationToken) =>
        Ok(await settings.SetAppointmentPolicyAsync(request, cancellationToken));

    [HttpGet("patient-numbers")]
    public async Task<IActionResult> GetPatientNumber(CancellationToken cancellationToken) =>
        Ok(await settings.GetPatientNumberAsync(cancellationToken));

    [HttpPut("patient-numbers")]
    public async Task<IActionResult> SetPatientNumber([FromBody] UpdatePatientNumberRequest request, CancellationToken cancellationToken) =>
        Ok(await settings.SetPatientNumberAsync(request, cancellationToken));
}
