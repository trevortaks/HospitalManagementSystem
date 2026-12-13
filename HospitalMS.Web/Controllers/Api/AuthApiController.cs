using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HospitalMS.Web.Controllers.Api;

[ApiController]
[Route("api/auth")]
[EnableRateLimiting("auth")]
public sealed class AuthApiController(IUserService userService) : ControllerBase
{
    /// <summary>
    /// Anyone may sign up as a Patient (the default when no role is given). Any other role
    /// needs an Admin's bearer token.
    /// </summary>
    [HttpPost("register")]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var role = string.IsNullOrWhiteSpace(request.Role) ? UserRoles.Patient : request.Role;
        if (!string.Equals(role, UserRoles.Patient, StringComparison.OrdinalIgnoreCase)
            && !User.IsInRole(UserRoles.Admin))
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                new { error = "Only an Admin can create staff accounts. Sign-up creates Patient accounts." });
        }

        try
        {
            var result = await userService.RegisterAsync(request with { Role = role }, cancellationToken);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await userService.LoginAsync(request, cancellationToken);
            return Ok(result);
        }
        catch (AccountLockedException locked)
        {
            return Unauthorized(new { error = locked.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(new { error = "Invalid username or password." });
        }
    }
}
