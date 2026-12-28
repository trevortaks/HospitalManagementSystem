using HospitalMS.Business;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>What everybody can do with their own account. The account is always that of the token.</summary>
[ApiController]
[Route("api/account")]
[Authorize]
public sealed class AccountController(
    ICurrentUser currentUser, IAccountRecoveryService recovery, ISecondFactorService secondFactor, AccountMailQueue mail, SignInRateLimiter limiter) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) => Ok(await secondFactor.GetMineAsync(currentUser.Id, cancellationToken));

    [HttpPost("password")]
    public Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken cancellationToken) =>
        GuardAsync(async () => await recovery.ChangePasswordAsync(currentUser.Id, request, cancellationToken));

    [HttpPost("verification-email")]
    public IActionResult SendVerification([FromServices] AccountOptions options)
    {
        if (options.Verification == EmailVerification.Off) return Conflict(new { message = "Email addresses are not confirmed on this server." });
        mail.Add(new AccountMail(AccountMailKind.EmailVerification, UserId: currentUser.Id));
        return Accepted();
    }

    [HttpPost("second-factor/start")]
    public Task<IActionResult> Start([FromBody] StartSecondFactorRequest request, CancellationToken cancellationToken) =>
        GuardAsync(async () => await secondFactor.StartAsync(currentUser.Id, request.Password, cancellationToken));

    [HttpPost("second-factor/confirm")]
    public Task<IActionResult> Confirm([FromBody] ConfirmSecondFactorRequest request, CancellationToken cancellationToken) =>
        GuardAsync(async () => await secondFactor.ConfirmAsync(currentUser.Id, request.Code, cancellationToken));

    [HttpPost("second-factor/disable")]
    public Task<IActionResult> Disable([FromBody] ProveSecondFactorRequest request, CancellationToken cancellationToken) =>
        GuardAsync(async () => { await secondFactor.DisableAsync(currentUser.Id, request, cancellationToken); return null; });

    [HttpPost("second-factor/recovery-codes")]
    public Task<IActionResult> RecoveryCodes([FromBody] ProveSecondFactorRequest request, CancellationToken cancellationToken) =>
        GuardAsync(async () => await secondFactor.ReplaceRecoveryCodesAsync(currentUser.Id, request, cancellationToken));

    /// <summary>These ask for the password or a code, so an open browser must not be a place to guess them.</summary>
    private async Task<IActionResult> GuardAsync(Func<Task<object?>> action)
    {
        if (!limiter.TryAcquireForUsername(User.Identity?.Name))
            return StatusCode(StatusCodes.Status429TooManyRequests, new { message = "Too many tries. Try again in a minute." });

        Response.Headers.CacheControl = "no-store";
        try { return await action() is { } result ? Ok(result) : NoContent(); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }
}
