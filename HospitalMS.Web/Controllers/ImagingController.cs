using HospitalMS.Business.Models;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("imaging")]
[RequireSession]
public sealed class ImagingController(IHttpClientFactory f) : AppController(f)
{

    [HttpGet]
    public async Task<IActionResult> Index(
        [FromQuery] Guid? patientId,
        [FromQuery] Guid? encounterId,
        [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        var client = Api();
        var qs = BuildQueryString(
            ("patientId", patientId?.ToString()),
            ("encounterId", encounterId?.ToString()),
            ("status", status));
        var requests = await client.GetFromJsonAsync<IReadOnlyList<ImagingRequestResponse>>(
            $"/api/imaging-requests{qs}", cancellationToken) ?? [];
        ViewBag.PatientId = patientId;
        ViewBag.StatusFilter = status;
        return View(requests);
    }

    [HttpGet("create")]
    public async Task<IActionResult> Create(
        [FromQuery] Guid? encounterId,
        [FromQuery] Guid? patientId,
        CancellationToken cancellationToken)
    {
        var client = Api();
        return await CreateFormAsync(client,
            new CreateImagingRequestRequest(encounterId ?? Guid.Empty, patientId ?? Guid.Empty, CurrentUserId(), string.Empty),
            await GetEncounterPickerAsync(client, encounterId, patientId, cancellationToken),
            cancellationToken);
    }

    [HttpPost("create")]
    public async Task<IActionResult> Create(CreateImagingRequestRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var picker = await GetEncounterPickerAsync(client, request.EncounterId, null, cancellationToken);
        if (picker.Selected is not { } encounter)
        {
            AddEncounterError();
            return await CreateFormAsync(client, request, picker, cancellationToken);
        }

        request = request with { PatientId = encounter.PatientId };
        var response = await client.PostAsJsonAsync("/api/imaging-requests", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, "Failed to create imaging request.");
            return await CreateFormAsync(client, request, picker, cancellationToken);
        }
        return RedirectToAction(nameof(Index), new { patientId = request.PatientId });
    }

    private async Task<IActionResult> CreateFormAsync(
        HttpClient client, CreateImagingRequestRequest request, EncounterPicker picker, CancellationToken cancellationToken)
    {
        ViewBag.Doctors = await GetUsersOrSelfAsync(client, cancellationToken, "Doctor");
        ViewBag.EncounterPicker = picker;
        return View(nameof(Create), request);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> RequestDetail(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        var request = await client.GetFromJsonAsync<ImagingRequestResponse>($"/api/imaging-requests/{id}", cancellationToken);
        if (request is null) return NotFound();

        var users = await client.GetFromJsonAsync<IReadOnlyList<UserSummary>>("/api/users", cancellationToken) ?? [];
        ViewBag.Radiologists = users.Where(u => u.Role is "Radiologist" or "Administrator").ToList();
        return View(request);
    }

    [HttpPost("{id:guid}/report")]
    public async Task<IActionResult> CreateReport(Guid id, CreateImagingReportRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        await client.PostAsJsonAsync($"/api/imaging-requests/{id}/report", request, cancellationToken);
        return RedirectToAction(nameof(RequestDetail), new { id });
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, Guid? patientId, CancellationToken cancellationToken)
    {
        var client = Api();
        await client.PatchAsync($"/api/imaging-requests/{id}/cancel", null, cancellationToken);
        return RedirectToAction(nameof(Index), new { patientId });
    }

    [HttpPost("{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromForm] string status, CancellationToken cancellationToken)
    {
        var client = Api();
        await client.PatchAsJsonAsync($"/api/imaging-requests/{id}/status", status, cancellationToken);
        return RedirectToAction(nameof(RequestDetail), new { id });
    }


}
