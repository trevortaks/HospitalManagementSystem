using HospitalMS.API.Infrastructure;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>The day's visits for reception, triage and the doctors, and what is left for accounts.</summary>
[ApiController]
[Route("api/visits")]
[RuleErrors]
public sealed class VisitsController(IVisitQueueService visits) : ControllerBase
{
    [HttpGet]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist)]
    public async Task<IActionResult> GetBoard(
        [FromQuery] DateOnly? date, [FromQuery] Guid? doctorUserId, [FromQuery] string[]? status, [FromQuery] string? text,
        CancellationToken cancellationToken) =>
        Ok(await visits.GetBoardAsync(date, doctorUserId, status ?? [], text, cancellationToken));

    [HttpGet("unbilled")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.AccountsManager)]
    public async Task<IActionResult> GetUnbilled(CancellationToken cancellationToken, [FromQuery] int days = 30) =>
        Ok(await visits.GetUnbilledAsync(days, cancellationToken));
}

/// <summary>Lab and imaging from the order to the doctor's review.</summary>
[ApiController]
[Route("api/results")]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.LabTechnician, UserRoles.Radiologist)]
[RuleErrors]
public sealed class ResultsController(IResultReviewService results) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] ResultQuery query, CancellationToken cancellationToken) =>
        Ok(await results.GetWorklistAsync(query, cancellationToken));

    [HttpPost("{kind}/{id:guid}/review")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Review(string kind, Guid id, CancellationToken cancellationToken)
    {
        await results.ReviewAsync(kind, id, cancellationToken);
        return NoContent();
    }
}

[ApiController]
[RuleErrors]
public sealed class TimelineController(IPatientTimelineService timeline) : ControllerBase
{
    [HttpGet("api/patients/{patientId:guid}/timeline")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist)]
    public async Task<IActionResult> Get(Guid patientId, [FromQuery] TimelineQuery query, CancellationToken cancellationToken) =>
        await timeline.GetAsync(patientId, Normalize(query), cancellationToken) is { } events ? Ok(events) : NotFound();

    /// <summary>Always the signed-in patient; no request can name another one.</summary>
    [HttpGet("api/portal/timeline")]
    [RoleBasedAuth(UserRoles.Patient)]
    public async Task<IActionResult> GetOwn([FromQuery] TimelineQuery query, CancellationToken cancellationToken) =>
        await timeline.GetOwnAsync(Normalize(query), cancellationToken) is { } events ? Ok(events) : NotFound();

    private static TimelineQuery Normalize(TimelineQuery query) =>
        query with { FromUtc = QueryDates.ToUtc(query.FromUtc), BeforeUtc = QueryDates.ToUtc(query.BeforeUtc) };
}
