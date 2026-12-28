using HospitalMS.Business.Services;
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
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var staff = await userService.GetStaffAsync(cancellationToken);
        // Patients only need to choose a doctor.
        return Ok(User.IsInRole(UserRoles.Patient) ? staff.Where(s => s.Role == UserRoles.Doctor) : staff);
    }
}
