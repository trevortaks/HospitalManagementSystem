using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

[ApiController]
[Route("api/users")]
[RoleBasedAuth(UserRoles.Admin)]
public sealed class UsersController(
    IUserService userService, IAccountAdminService accounts, IAuditService auditService, AccountMailQueue mail) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var users = await userService.GetAllAsync(cancellationToken);
        return Ok(users);
    }

    /// <summary>One page of the accounts with their profiles, for example of the doctors.</summary>
    [HttpGet("page")]
    public async Task<IActionResult> GetPage([FromQuery] ListQuery query, [FromQuery] string? role, CancellationToken cancellationToken) =>
        Ok(await userService.GetPageAsync(query, role, cancellationToken));

    [HttpGet("counts")]
    public async Task<IActionResult> GetCounts(CancellationToken cancellationToken) => Ok(await userService.CountByRoleAsync(cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var user = await userService.GetByIdAsync(id, cancellationToken);
        return user is null ? NotFound() : Ok(user);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] RegisterRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var created = await userService.CreateUserAsync(request, cancellationToken);
            mail.Add(new AccountMail(AccountMailKind.EmailVerification, UserId: created.Id));
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPut("{id:guid}/profile")]
    public async Task<IActionResult> UpdateProfile(Guid id, [FromBody] UpdateUserProfileRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await userService.UpdateProfileAsync(id, request, cancellationToken)); }
        catch (KeyNotFoundException) { return NotFound(); }
    }

    [HttpPost("{id:guid}/toggle-active")]
    public async Task<IActionResult> ToggleActive(Guid id, CancellationToken cancellationToken)
    {
        try { return Ok(await userService.ToggleActiveAsync(id, cancellationToken)); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] AccountQuery query, CancellationToken cancellationToken) =>
        Ok(await accounts.SearchAsync(query, cancellationToken));

    [HttpGet("{id:guid}/details")]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken) =>
        await accounts.GetAsync(id, cancellationToken) is { } details ? Ok(details) : NotFound();

    /// <summary>What was done to the account and what it did, the latest first.</summary>
    [HttpGet("{id:guid}/activity")]
    public async Task<IActionResult> Activity(Guid id, CancellationToken cancellationToken, [FromQuery] int page = 1) =>
        Ok(await auditService.SearchAsync(new AuditEntryFilter(AccountId: id), page, 25, cancellationToken));

    [HttpPut("{id:guid}/active")]
    public Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken) =>
        DoAsync(() => userService.SetActiveAsync(id, request.Active, cancellationToken));

    [HttpPut("{id:guid}/email")]
    public Task<IActionResult> ChangeEmail(Guid id, [FromBody] ChangeEmailRequest request, CancellationToken cancellationToken) =>
        DoAsync(() => accounts.ChangeEmailAsync(id, request.Email, cancellationToken));

    [HttpPost("{id:guid}/end-sessions")]
    public Task<IActionResult> EndSessions(Guid id, CancellationToken cancellationToken) =>
        DoAsync(() => accounts.EndSessionsAsync(id, cancellationToken));

    [HttpPost("{id:guid}/reset-second-factor")]
    public Task<IActionResult> ResetSecondFactor(Guid id, CancellationToken cancellationToken) =>
        DoAsync(() => accounts.ResetSecondFactorAsync(id, cancellationToken));

    [HttpPost("{id:guid}/reset-password")]
    public async Task<IActionResult> ResetPassword(Guid id, [FromBody] AdminResetRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        AdminResetResponse? result = null;
        var refused = await DoAsync(async () => result = await accounts.ResetPasswordAsync(id, request.SendEmail, cancellationToken));
        return result is null ? refused : Ok(result);
    }

    private async Task<IActionResult> DoAsync(Func<Task> change)
    {
        try { await change(); return NoContent(); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }
}
