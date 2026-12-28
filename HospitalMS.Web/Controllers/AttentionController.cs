using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

/// <summary>The content of the bell in the top bar, which js/site.js loads into every page.</summary>
[Route("attention")]
[RequireSession]
public sealed class AttentionController(IHttpClientFactory f) : AppController(f)
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var client = Api();
        var mine = client.GetFromJsonAsync<NotificationsResponse>("/api/notifications?unread=true&pageSize=5", cancellationToken);
        var work = Role == UserRoles.Patient ? null : await client.GetFromJsonAsync<IReadOnlyList<AttentionItem>>("/api/attention", cancellationToken) ?? [];
        return PartialView(new BellPage(work, (await mine)!));
    }
}
