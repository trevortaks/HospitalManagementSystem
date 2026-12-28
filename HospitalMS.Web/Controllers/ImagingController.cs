using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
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
    [RequireSession(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Create(
        [FromQuery] Guid? encounterId,
        [FromQuery] Guid? patientId,
        CancellationToken cancellationToken)
    {
        var client = Api();
        var users = await GetStaffAsync(client, cancellationToken);
        ViewBag.Doctors = users.Where(u => u.Role == "Doctor").ToList();
        ViewBag.PatientPicker = await GetPatientPickerAsync(client, patientId, cancellationToken);

        return View(new CreateImagingRequestRequest(
            encounterId ?? Guid.Empty,
            patientId ?? Guid.Empty,
            Guid.Empty,
            string.Empty));
    }

    [HttpPost("create")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Create(CreateImagingRequestRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PostAsJsonAsync("/api/imaging-requests", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, "Failed to create imaging request.");
            ViewBag.PatientPicker = await GetPatientPickerAsync(client, request.PatientId, cancellationToken);
            var users = await GetStaffAsync(client, cancellationToken);
            ViewBag.Doctors = users.Where(u => u.Role == "Doctor").ToList();
            return View(request);
        }
        return RedirectToAction(nameof(Index), new { patientId = request.PatientId });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> RequestDetail(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        var request = await client.GetFromJsonAsync<ImagingRequestResponse>($"/api/imaging-requests/{id}", cancellationToken);
        if (request is null) return NotFound();

        var users = await GetStaffAsync(client, cancellationToken);
        ViewBag.Radiologists = users.Where(u => u.Role == "Radiologist").ToList();
        return View(request);
    }

    [HttpPost("{id:guid}/report")]
    public async Task<IActionResult> CreateReport(Guid id, CreateImagingReportRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        using var response = await client.PostAsJsonAsync($"/api/imaging-requests/{id}/report", request, cancellationToken);
        if (!response.IsSuccessStatusCode) TempData["Error"] = await ApiErrorAsync(response, "The report could not be saved.", cancellationToken);
        return RedirectToAction(nameof(RequestDetail), new { id });
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, Guid? patientId, CancellationToken cancellationToken)
    {
        var client = Api();
        using var response = await client.PatchAsync($"/api/imaging-requests/{id}/cancel", null, cancellationToken);
        if (response.IsSuccessStatusCode) TempData["SuccessMessage"] = "Imaging request cancelled.";
        else TempData["Error"] = await ApiErrorAsync(response, "The request could not be cancelled.", cancellationToken);
        return RedirectToAction(nameof(Index), new { patientId });
    }

    [HttpPost("{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromForm] string status, CancellationToken cancellationToken)
    {
        var client = Api();
        using var response = await client.PatchAsJsonAsync($"/api/imaging-requests/{id}/status", status, cancellationToken);
        if (!response.IsSuccessStatusCode) TempData["Error"] = await ApiErrorAsync(response, "The request could not be changed.", cancellationToken);
        return RedirectToAction(nameof(RequestDetail), new { id });
    }


}
