using HospitalMS.Common.Time;
using HospitalMS.Web.Models;
using HospitalMS.Business.Models;
using HospitalMS.Web.Filters;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("audit")]
[RequireSession]
public sealed class AuditController(IHttpClientFactory f, HospitalClock clock) : AppController(f)
{

    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] AuditFilter filter, CancellationToken cancellationToken, [FromQuery] int page = 1)
    {
        // The log's days are days in the hospital.
        var qs = BuildQueryString(
            ("entityType", filter.EntityType), ("action", filter.Action), ("user", filter.User),
            ("from", filter.From is { } from ? clock.Day(from).FromUtc.ToString("O") : null),
            ("to", filter.To is { } to ? clock.Day(to).ToUtc.AddTicks(-10).ToString("O") : null),
            ("page", page.ToString()));
        return View(new AuditPage(
            (await Api().GetFromJsonAsync<PagedResult<AuditEntryResponse>>($"/api/audit-entries/search{qs}", cancellationToken))!, filter));
    }
}
