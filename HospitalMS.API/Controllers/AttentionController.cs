using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>The bell: how much work waits for the signed-in member of staff.</summary>
[ApiController]
[Route("api/attention")]
[RoleBasedAuth(
    UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist, UserRoles.LabTechnician,
    UserRoles.Pharmacist, UserRoles.AccountsManager, UserRoles.Radiologist, UserRoles.HRManager)]
public sealed class AttentionController(IAttentionService attention) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) => Ok(await attention.GetAsync(cancellationToken));
}
