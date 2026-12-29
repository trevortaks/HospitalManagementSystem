using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

/// <summary>How the installation is doing, for Admins. It shows; there is nothing to start or restore here.</summary>
[Route("system-status")]
[RequireSession(UserRoles.Admin)]
public sealed class SystemController(IHttpClientFactory f) : AppController(f)
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await Api().GetFromJsonAsync<BackupStatusResponse>("/diagnostics/backups", cancellationToken));
}
