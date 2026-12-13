using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("quality")]
[Authorize]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse)]
public sealed class QualityController(IQualityService qualityService) : AppController
{
    [HttpGet("")]
    public async Task<IActionResult> Incidents(
        [FromQuery] string? status, [FromQuery] string? severity, [FromQuery] int? page, CancellationToken ct)
    {
        var incidents = await qualityService.GetIncidentsPageAsync(
            string.IsNullOrEmpty(status) ? null : status,
            string.IsNullOrEmpty(severity) ? null : severity,
            new PageRequest(page), ct);

        ViewData["Title"]      = "Quality Incidents";
        ViewData["ActivePage"] = "Quality";
        ViewData["CurrentStatus"]   = status;
        ViewData["CurrentSeverity"] = severity;
        return View(incidents);
    }

    [HttpGet("feedback")]
    public async Task<IActionResult> Feedback(CancellationToken ct)
    {
        var feedback = await qualityService.GetFeedbackAsync(null, ct);
        var summary  = await qualityService.GetSummaryAsync(ct);

        ViewData["Title"]      = "Patient Feedback";
        ViewData["ActivePage"] = "Quality";
        ViewData["Summary"]    = summary;
        return View(feedback.ToList());
    }

    [HttpPost("incidents/create")]
    public async Task<IActionResult> CreateIncident([FromForm] CreateQualityIncidentRequest request, CancellationToken ct)
    {
        await RunWithToastAsync(() => qualityService.CreateIncidentAsync(request, ct), "Failed to report incident.");
        return RedirectToAction(nameof(Incidents));
    }

    [HttpPost("incidents/{id:guid}/assign")]
    public async Task<IActionResult> Assign(Guid id, [FromForm] AssignQualityIncidentRequest request, CancellationToken ct)
    {
        await RunWithToastAsync(() => qualityService.AssignIncidentAsync(id, request, ct), "Failed to assign incident.");
        return RedirectToAction(nameof(Incidents));
    }

    [HttpPost("incidents/{id:guid}/resolve")]
    public async Task<IActionResult> Resolve(Guid id, [FromForm] ResolveQualityIncidentRequest request, CancellationToken ct)
    {
        await RunWithToastAsync(() => qualityService.ResolveIncidentAsync(id, request, ct), "Failed to resolve incident.");
        return RedirectToAction(nameof(Incidents));
    }

    [HttpPost("incidents/{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, CancellationToken ct)
    {
        await RunWithToastAsync(() => qualityService.CloseIncidentAsync(id, ct), "Failed to close incident.");
        return RedirectToAction(nameof(Incidents));
    }

    [HttpPost("feedback/submit")]
    public async Task<IActionResult> SubmitFeedback([FromForm] CreatePatientFeedbackRequest request, CancellationToken ct)
    {
        await RunWithToastAsync(() => qualityService.SubmitFeedbackAsync(request, ct), "Failed to submit feedback.");
        return RedirectToAction(nameof(Feedback));
    }
}
