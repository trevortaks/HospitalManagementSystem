using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("audit")]
[Authorize]
[RoleBasedAuth(UserRoles.Admin)]
public sealed class AuditController(IAuditService auditService) : AppController
{
    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] string? entityType,
        [FromQuery] string? action,
        [FromQuery] Guid? userId,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] int? page, CancellationToken cancellationToken)
    {
        var filter = new AuditEntryFilter(
            string.IsNullOrWhiteSpace(entityType) ? null : entityType,
            null,
            string.IsNullOrWhiteSpace(action) ? null : action,
            userId, from, to);
        var entries = await auditService.GetEntriesPageAsync(filter, new PageRequest(page, 50), cancellationToken);

        ViewBag.EntityType = entityType;
        ViewBag.Action     = action;
        ViewBag.UserId     = userId;
        ViewBag.From       = from;
        ViewBag.To         = to;
        ViewData["Title"]      = "Audit Log";
        ViewData["ActivePage"] = "Audit";
        return View(entries);
    }
}
