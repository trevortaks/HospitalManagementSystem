using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>
/// Names of active staff for pick lists, for any signed-in user. Full account
/// details stay behind the Admin-only <see cref="UsersController"/>.
/// </summary>
[ApiController]
[Route("api/staff")]
[Authorize]
public sealed class StaffController(IUserService userService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string[] roles, CancellationToken cancellationToken) =>
        // Patients only need to choose a doctor.
        Ok(await userService.GetStaffAsync(User.IsInRole(UserRoles.Patient) ? [UserRoles.Doctor] : roles, cancellationToken));

    /// <summary>How many active people there are in each role. Who else has an account is for Admins.</summary>
    [HttpGet("counts")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist, UserRoles.LabTechnician, UserRoles.Radiologist, UserRoles.Pharmacist, UserRoles.AccountsManager, UserRoles.HRManager)]
    public async Task<IActionResult> GetCounts(CancellationToken cancellationToken) =>
        Ok((await userService.CountByRoleAsync(cancellationToken)).Where(c => c.Role != UserRoles.Patient).ToDictionary(c => c.Role, c => c.Active));

    /// <summary>The name of one person, also when the account is no longer active.</summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken) =>
        await userService.GetStaffMemberAsync(id, cancellationToken) is { } member && (!User.IsInRole(UserRoles.Patient) || member.Role == UserRoles.Doctor)
            ? Ok(member) : NotFound();
}
