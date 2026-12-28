using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Common.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HospitalMS.API.Controllers;

[ApiController]
[Route("api/auth")]
[AllowAnonymous]
public sealed class AuthController(
    IUserService userService, SignInRateLimiter signInLimiter, AdminSetupGate setupGate) : ControllerBase
{
    [HttpGet("setup-required")]
    [DisableRateLimiting]
    public async Task<IActionResult> SetupRequired(CancellationToken cancellationToken) =>
        Ok(await userService.IsSetupRequiredAsync(cancellationToken));

    /// <summary>
    /// First-run setup only: anonymous, creates the first Admin and is refused afterwards.
    /// Every other account is created by an Admin through POST /api/users.
    /// </summary>
    [HttpPost("register")]
    [EnableRateLimiting("register")]
    public async Task<IActionResult> Register(
        [FromBody] SetupAdminRequest request,
        CancellationToken cancellationToken)
    {
        // "message" rather than "error" and not 403, so that the setup page shows this text.
        if (!setupGate.Allows(request.SetupToken))
            return BadRequest(new { message = $"The setup password is wrong, or {AdminSetupGate.SettingName} is not configured on the server." });

        try
        {
            var result = await userService.RegisterFirstAdminAsync(
                new RegisterRequest(request.Username, request.Email, request.Password, UserRoles.Admin), cancellationToken);
            return Ok(result);
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = ex.Message });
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

    /// <summary>
    /// Public sign-up for patients. The account sees nothing until staff link it to a patient record,
    /// see <see cref="PatientLinkRequestsController"/>.
    /// </summary>
    [HttpPost("sign-up")]
    [EnableRateLimiting("sign-up")]
    public async Task<IActionResult> SignUp([FromBody] PatientSignUpRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await userService.SignUpPatientAsync(request, cancellationToken)); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        if (!signInLimiter.TryAcquireForUsername(request.Username))
        {
            return StatusCode(
                StatusCodes.Status429TooManyRequests,
                new { error = "Too many sign-in attempts. Try again in a minute." });
        }

        try
        {
            var result = await userService.LoginAsync(request, cancellationToken);
            return Ok(result);
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(new { error = "Invalid username or password." });
        }
    }
}
