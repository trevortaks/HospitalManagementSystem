using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HospitalMS.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IUserService userService, SignInRateLimiter signInLimiter) : ControllerBase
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
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await userService.RegisterFirstAdminAsync(request, cancellationToken);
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
