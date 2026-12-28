using System.Net;
using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

public sealed class CalendarFeedController(IHttpClientFactory f) : AppController(f)
{
    public const string FeedClient = "CalendarFeed";
    private const string NewTokenKey = "CalendarFeedToken";

    [HttpGet("appointments/calendar-feed")]
    [RequireSession(UserRoles.Doctor)]
    [ResponseCache(NoStore = true)]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewBag.NewToken = TempData[NewTokenKey]; // shown once, right after it is created
        return View(await Api().GetFromJsonAsync<CalendarFeedStatus>("/api/calendar-feed", cancellationToken));
    }

    [HttpPost("appointments/calendar-feed")]
    [RequireSession(UserRoles.Doctor)]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsync("/api/calendar-feed", null, cancellationToken);
        response.EnsureSuccessStatusCode();
        TempData[NewTokenKey] = (await response.Content.ReadFromJsonAsync<CalendarFeedCreated>(cancellationToken))!.Token;
        return RedirectToAction("Index");
    }

    [HttpPost("appointments/calendar-feed/disable")]
    [RequireSession(UserRoles.Doctor)]
    public async Task<IActionResult> Disable(CancellationToken cancellationToken)
    {
        using var response = await Api().DeleteAsync("/api/calendar-feed", cancellationToken);
        response.EnsureSuccessStatusCode();
        TempData["SuccessMessage"] = "Calendar sync turned off.";
        return RedirectToAction("Index");
    }

    /// <summary>
    /// What Outlook and Google fetch. They cannot sign in, so the token in the address is the only key.
    /// deploy/deploy.sh lets exactly this address past the site password: change both together.
    /// </summary>
    [HttpGet("calendar-feeds/{token:length(43)}.ics")]
    [HttpHead("calendar-feeds/{token:length(43)}.ics")]
    [ResponseCache(NoStore = true)]
    public async Task<IActionResult> Feed(string token, [FromServices] IHttpClientFactory clients, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/calendar-feed/events");
        request.Headers.TryAddWithoutValidation(CalendarFeed.TokenHeader, token);
        try
        {
            using var response = await clients.CreateClient(FeedClient).SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
                return File(await response.Content.ReadAsByteArrayAsync(cancellationToken), "text/calendar; charset=utf-8");
            return response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest
                ? NotFound()
                : StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
        catch (HttpRequestException) // left unhandled it would be logged, along with the secret address
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }
}
