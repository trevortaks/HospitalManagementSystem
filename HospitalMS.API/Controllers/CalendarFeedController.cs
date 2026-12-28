using System.Security.Claims;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>Doctors manage their own calendar feed; the feed itself is read with its secret token instead of a sign-in.</summary>
[ApiController]
[Route("api/calendar-feed")]
public sealed class CalendarFeedController(ICalendarFeedService feedService) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    [RoleBasedAuth(UserRoles.Doctor)]
    public async Task<IActionResult> GetStatus(CancellationToken cancellationToken) =>
        Ok(new CalendarFeedStatus(await feedService.IsEnabledAsync(UserId, cancellationToken)));

    [HttpPost]
    [RoleBasedAuth(UserRoles.Doctor)]
    public async Task<IActionResult> Create(CancellationToken cancellationToken) =>
        Ok(new CalendarFeedCreated(await feedService.CreateTokenAsync(UserId, cancellationToken)));

    [HttpDelete]
    [RoleBasedAuth(UserRoles.Doctor)]
    public async Task<IActionResult> Disable(CancellationToken cancellationToken)
    {
        await feedService.DisableAsync(UserId, cancellationToken);
        return NoContent();
    }

    [HttpGet("events")]
    [AllowAnonymous]
    public async Task<IActionResult> Events([FromHeader(Name = CalendarFeed.TokenHeader)] string token, CancellationToken cancellationToken)
    {
        var feed = await feedService.GetFeedAsync(token, cancellationToken);
        return feed is null ? NotFound() : Content(feed, "text/calendar");
    }
}
