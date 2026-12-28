using HospitalMS.Business;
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
    IUserService userService, SignInRateLimiter signInLimiter, AdminSetupGate setupGate,
    ISecondFactorService secondFactor, IAccountRecoveryService recovery, AccountMailQueue mail) : ControllerBase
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
        try
        {
            var result = await userService.SignUpPatientAsync(request, cancellationToken);
            mail.Add(new AccountMail(AccountMailKind.EmailVerification, UserId: result.UserId));
            return Ok(result);
        }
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

    /// <summary>The second step, for accounts with an authenticator app. Tries are counted per account in the database.</summary>
    [HttpPost("second-factor")]
    public async Task<IActionResult> SecondFactor([FromBody] SecondFactorRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await secondFactor.SignInAsync(request, cancellationToken)); }
        catch (UnauthorizedAccessException ex) { return BadRequest(new { message = ex.Message }); }
        catch (TimeoutException ex) { return Unauthorized(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return StatusCode(StatusCodes.Status429TooManyRequests, new { message = ex.Message }); }
    }

    /// <summary>Always the same answer, at once: whether there is such an account is found out afterwards.</summary>
    [HttpPost("forgot-password")]
    [EnableRateLimiting("recovery")]
    public IActionResult ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        if (request.Account is { Length: > 0 and <= AccountRules.MaxEmailLength }) mail.Add(new AccountMail(AccountMailKind.PasswordReset, request.Account));
        return Accepted();
    }

    [HttpPost("reset-password")]
    [EnableRateLimiting("recovery")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        try { await recovery.ResetPasswordAsync(request, cancellationToken); return NoContent(); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("verify-email")]
    [EnableRateLimiting("recovery")]
    public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailRequest request, CancellationToken cancellationToken)
    {
        try { await recovery.VerifyEmailAsync(request.Token, cancellationToken); return NoContent(); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    /// <summary>What the public pages may offer. Nothing about any account.</summary>
    [HttpGet("options")]
    [DisableRateLimiting]
    public IActionResult Options([FromServices] AccountOptions options) => Ok(new SignInOptions(options.EmailReady));
}
