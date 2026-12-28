using HospitalMS.API.Infrastructure;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>Emails and text messages: which are sent, in which words, and what became of each. The texts that were sent are not kept.</summary>
[ApiController]
[Route("api/messages")]
[RoleBasedAuth(UserRoles.Admin)]
[RuleErrors]
public sealed class MessagesController(IMessageAdminService messages) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] ListQuery list, [FromQuery] string? channel, CancellationToken cancellationToken) =>
        Ok(await messages.SearchAsync(list, channel, cancellationToken));

    [HttpPost("{id:guid}/retry")]
    public Task<IActionResult> Retry(Guid id, CancellationToken cancellationToken) => DoneAsync(messages.RetryAsync(id, cancellationToken));

    [HttpPost("{id:guid}/set-aside")]
    public Task<IActionResult> SetAside(Guid id, CancellationToken cancellationToken) => DoneAsync(messages.SetAsideAsync(id, cancellationToken));

    [HttpPost("set-aside")]
    public Task<IActionResult> SetAllAside(CancellationToken cancellationToken) => DoneAsync(messages.SetAsideAsync(null, cancellationToken));

    [HttpGet("settings")]
    public async Task<IActionResult> GetSettings(CancellationToken cancellationToken) => Ok(await messages.GetSettingsAsync(cancellationToken));

    [HttpPut("settings")]
    public Task<IActionResult> SetChoices([FromBody] UpdateMessageChoicesRequest request, CancellationToken cancellationToken) =>
        DoneAsync(messages.SetChoicesAsync(request, cancellationToken));

    [HttpPut("templates/{channel}/{kind}")]
    public Task<IActionResult> SetTemplate(string channel, string kind, [FromBody] UpdateMessageTemplateRequest request, CancellationToken cancellationToken) =>
        DoneAsync(messages.SetTemplateAsync(channel, kind, request, cancellationToken));

    private async Task<IActionResult> DoneAsync(Task work)
    {
        await work;
        return NoContent();
    }
}
