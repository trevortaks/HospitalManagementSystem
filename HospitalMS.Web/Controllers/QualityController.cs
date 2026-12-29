using HospitalMS.Business.Models;
using HospitalMS.Web.Filters;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("quality")]
[RequireSession]
public sealed class QualityController(IHttpClientFactory f) : AppController(f)
{

    [HttpGet("")]
    public async Task<IActionResult> Incidents([FromQuery] ListQuery query, [FromQuery] string? severity, CancellationToken ct) =>
        View(await GetPageAsync<QualityIncidentResponse>(Api(), "/api/quality/incidents/search", query, ct, ("severity", severity)));

    [HttpGet("feedback")]
    public async Task<IActionResult> Feedback([FromQuery] ListQuery query, CancellationToken ct)
    {
        var client = Api();
        ViewData["Summary"] = await client.GetFromJsonAsync<QualitySummary>("/api/quality/summary", ct);
        return View(await GetPageAsync<PatientFeedbackResponse>(client, "/api/quality/feedback/search", query, ct));
    }

    [HttpPost("incidents/create")]
    public async Task<IActionResult> CreateIncident([FromForm] CreateQualityIncidentRequest request, CancellationToken ct)
    {
        var client   = Api();
        var response = await client.PostAsJsonAsync("/api/quality/incidents", request, ct);
        return RedirectToAction(nameof(Incidents));
    }

    [HttpPost("incidents/{id:guid}/assign")]
    public async Task<IActionResult> Assign(Guid id, [FromForm] AssignQualityIncidentRequest request, CancellationToken ct)
    {
        var client = Api();
        await client.PostAsJsonAsync($"/api/quality/incidents/{id}/assign", request, ct);
        return RedirectToAction(nameof(Incidents));
    }

    [HttpPost("incidents/{id:guid}/resolve")]
    public async Task<IActionResult> Resolve(Guid id, [FromForm] ResolveQualityIncidentRequest request, CancellationToken ct)
    {
        var client = Api();
        await client.PostAsJsonAsync($"/api/quality/incidents/{id}/resolve", request, ct);
        return RedirectToAction(nameof(Incidents));
    }

    [HttpPost("incidents/{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, CancellationToken ct)
    {
        var client = Api();
        await client.PostAsJsonAsync($"/api/quality/incidents/{id}/close", new { }, ct);
        return RedirectToAction(nameof(Incidents));
    }

    [HttpPost("feedback/submit")]
    public async Task<IActionResult> SubmitFeedback([FromForm] CreatePatientFeedbackRequest request, CancellationToken ct)
    {
        var client = Api();
        var response = await client.PostAsJsonAsync("/api/quality/feedback", request, ct);
        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = "Feedback saved.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "The feedback could not be saved.", ct);
        return RedirectToAction(nameof(Feedback));
    }

}
