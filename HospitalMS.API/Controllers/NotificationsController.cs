using HospitalMS.API.Infrastructure;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>What happened and concerns the signed-in person, whatever their role. Always their own; work that waits is under api/attention.</summary>
[ApiController]
[Route("api/notifications")]
[Authorize]
[RuleErrors]
public sealed class NotificationsController(INotificationService notifications) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken, [FromQuery] bool unread = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 25) =>
        Ok(await notifications.GetAsync(unread, page, pageSize, cancellationToken));

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken) => Ok(await notifications.MarkReadAsync(id, cancellationToken));

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead([FromBody] MarkNotificationsReadRequest request, CancellationToken cancellationToken)
    {
        await notifications.MarkAllReadAsync(request.UpToUtc, cancellationToken);
        return NoContent();
    }

    [HttpGet("preferences")]
    public async Task<IActionResult> GetPreferences(CancellationToken cancellationToken) => Ok(await notifications.GetPreferencesAsync(cancellationToken));

    [HttpPut("preferences")]
    public async Task<IActionResult> SetPreferences([FromBody] UpdateNotificationPreferencesRequest request, CancellationToken cancellationToken) =>
        Ok(await notifications.SetPreferencesAsync(request, cancellationToken));
}
