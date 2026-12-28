using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>Appointments from before the scheduling rules that break them. Reads only.</summary>
[ApiController]
[Route("api/scheduling/overlaps")]
[RoleBasedAuth(UserRoles.Admin)]
public sealed class SchedulingChecksController(AppointmentOverlapGuard guard) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) => Ok(await guard.GetReportAsync(cancellationToken));
}
