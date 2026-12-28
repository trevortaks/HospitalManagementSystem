using HospitalMS.Business.Models;
using HospitalMS.Web.Filters;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

/// <summary>The content of the bell in the top bar, which js/site.js loads into every page.</summary>
[Route("attention")]
[RequireSession]
public sealed class AttentionController(IHttpClientFactory f) : AppController(f)
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        PartialView(await Api().GetFromJsonAsync<IReadOnlyList<AttentionItem>>("/api/attention", cancellationToken) ?? []);
}
