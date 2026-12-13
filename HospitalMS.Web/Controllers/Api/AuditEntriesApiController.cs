using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers.Api;

[ApiController]
[Route("api/audit-entries")]
[RoleBasedAuth(UserRoles.Admin)]
public sealed class AuditEntriesApiController(IAuditService auditService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetEntries(
        [FromQuery] string? entityType,
        [FromQuery] Guid? entityId,
        [FromQuery] string? action,
        [FromQuery] Guid? userId,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] int? page = null,
        [FromQuery] int? pageSize = null,
        [FromQuery] int? limit = null, // older name for pageSize
        CancellationToken cancellationToken = default)
    {
        var filter = new AuditEntryFilter(entityType, entityId, action, userId, from, to);
        return this.OkPaged(await auditService.GetEntriesPageAsync(
            filter, PagingHeaders.ApiPage(page, pageSize ?? limit), cancellationToken));
    }

    [HttpGet("entity/{entityType}/{entityId:guid}")]
    public async Task<IActionResult> GetByEntity(string entityType, Guid entityId, CancellationToken cancellationToken)
    {
        var entries = await auditService.GetEntriesByEntityAsync(entityType, entityId, cancellationToken);
        return Ok(entries);
    }

    [HttpPost]
    public async Task<IActionResult> CreateEntry([FromBody] CreateAuditEntryRequest request, CancellationToken cancellationToken)
    {
        var result = await auditService.LogAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetEntries), new { }, result);
    }
}
