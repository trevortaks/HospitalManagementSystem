using HospitalMS.API.Infrastructure;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

/// <summary>
/// Stays in the hospital. A doctor approves the discharge, a nurse records that the patient has left. Notes, summaries
/// and doses carry the name of who is signed in, so an Admin cannot write them.
/// </summary>
[ApiController]
[Route("api/inpatients")]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse)]
[RuleErrors]
public sealed class InpatientsController(IAdmissionService admissions, IMedicationRoundService medication) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetCurrent([FromQuery] Guid? wardId, [FromQuery] Guid? doctorUserId, CancellationToken cancellationToken) =>
        Ok(await admissions.GetCurrentAsync(wardId, doctorUserId, cancellationToken));

    [HttpGet("past")]
    public async Task<IActionResult> GetPast([FromQuery] string? text, [FromQuery] int page = 1, CancellationToken cancellationToken = default) =>
        Ok(await admissions.GetPastAsync(text, page, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        await admissions.GetAsync(id, cancellationToken) is { } admission ? Ok(admission) : NotFound();

    /// <summary>The stay of an encounter; an empty list for any other encounter.</summary>
    [HttpGet("by-encounter/{encounterId:guid}")]
    public async Task<IActionResult> FindByEncounter(Guid encounterId, CancellationToken cancellationToken) =>
        Ok(await admissions.FindByEncounterAsync(encounterId, cancellationToken) is { } id ? new[] { id } : []);

    [HttpPost]
    public async Task<IActionResult> Admit([FromBody] AdmitPatientRequest request, CancellationToken cancellationToken) =>
        Ok(new { id = await admissions.AdmitAsync(request, cancellationToken) });

    [HttpPost("register/{allocationId:guid}")]
    public async Task<IActionResult> Register(Guid allocationId, [FromBody] RegisterStayRequest request, CancellationToken cancellationToken) =>
        Ok(new { id = await admissions.RegisterAsync(allocationId, request, cancellationToken) });

    [HttpPost("{id:guid}/transfer")]
    public Task<IActionResult> Transfer(Guid id, [FromBody] TransferPatientRequest request, CancellationToken cancellationToken) =>
        DoneAsync(admissions.TransferAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/notes")]
    [RoleBasedAuth(UserRoles.Doctor, UserRoles.Nurse)]
    public Task<IActionResult> AddNote(Guid id, [FromBody] AddAdmissionNoteRequest request, CancellationToken cancellationToken) =>
        DoneAsync(admissions.AddNoteAsync(id, request, cancellationToken));

    [HttpPut("{id:guid}/summary")]
    [RoleBasedAuth(UserRoles.Doctor)]
    public Task<IActionResult> SaveSummary(Guid id, [FromBody] DischargeSummaryRequest request, CancellationToken cancellationToken) =>
        DoneAsync(admissions.SaveSummaryAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/withdraw-approval")]
    [RoleBasedAuth(UserRoles.Doctor)]
    public Task<IActionResult> WithdrawApproval(Guid id, CancellationToken cancellationToken) =>
        DoneAsync(admissions.WithdrawApprovalAsync(id, cancellationToken));

    [HttpPost("{id:guid}/left")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Nurse)]
    public Task<IActionResult> RecordLeft(Guid id, CancellationToken cancellationToken) =>
        DoneAsync(admissions.RecordLeftAsync(id, cancellationToken));

    [HttpGet("{id:guid}/medication")]
    public async Task<IActionResult> GetChart(Guid id, CancellationToken cancellationToken) => Ok(await medication.GetChartAsync(id, cancellationToken));

    [HttpGet("medication-due")]
    public async Task<IActionResult> GetDue([FromQuery] Guid? wardId, CancellationToken cancellationToken) => Ok(await medication.GetDueAsync(wardId, cancellationToken));

    [HttpPut("medication/{prescriptionId:guid}/times")]
    [RoleBasedAuth(UserRoles.Doctor, UserRoles.Nurse)]
    public Task<IActionResult> SetTimes(Guid prescriptionId, [FromBody] SetMedicationTimesRequest request, CancellationToken cancellationToken) =>
        DoneAsync(medication.SetTimesAsync(prescriptionId, request, cancellationToken));

    [HttpPost("medication/{prescriptionId:guid}/doses")]
    [RoleBasedAuth(UserRoles.Doctor, UserRoles.Nurse)]
    public Task<IActionResult> RecordDose(Guid prescriptionId, [FromBody] RecordDoseRequest request, CancellationToken cancellationToken) =>
        DoneAsync(medication.RecordAsync(prescriptionId, request, cancellationToken));

    [HttpPost("medication/doses/{doseId:guid}/void")]
    [RoleBasedAuth(UserRoles.Doctor, UserRoles.Nurse)]
    public Task<IActionResult> VoidDose(Guid doseId, [FromBody] VoidDoseRequest request, CancellationToken cancellationToken) =>
        DoneAsync(medication.VoidAsync(doseId, request, cancellationToken));

    private async Task<IActionResult> DoneAsync(Task task)
    {
        await task;
        return NoContent();
    }
}
