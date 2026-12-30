using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("insurance")]
[RequireSession]
public sealed class InsuranceWebController(IHttpClientFactory f) : AppController(f)
{

    [HttpGet("providers")]
    public async Task<IActionResult> Providers(CancellationToken cancellationToken)
    {
        var client = Api();
        var providers = await client.GetFromJsonAsync<IReadOnlyList<InsuranceProviderResponse>>("/api/insurance/providers", cancellationToken) ?? [];
        ViewBag.Tariffs = await client.GetFromJsonAsync<IReadOnlyList<TariffScheduleResponse>>("/api/tariffs", cancellationToken) ?? [];
        ViewData["Title"] = "Insurance Providers";
        ViewData["ActivePage"] = "Insurance";
        return View(providers);
    }

    [HttpGet("providers/create")]
    [RequireSession(UserRoles.Admin)]
    public IActionResult CreateProvider()
    {
        ViewData["Title"] = "New Insurance Provider";
        ViewData["ActivePage"] = "Insurance";
        return View();
    }

    [HttpPost("providers/create")]
    [RequireSession(UserRoles.Admin)]
    public async Task<IActionResult> CreateProvider(CreateInsuranceProviderRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        await client.PostAsJsonAsync("/api/insurance/providers", request, cancellationToken);
        return RedirectToAction(nameof(Providers));
    }

    [HttpPost("providers/{id:guid}/toggle")]
    public async Task<IActionResult> ToggleProvider(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        await client.PatchAsync($"/api/insurance/providers/{id}/toggle-active", null, cancellationToken);
        return RedirectToAction(nameof(Providers));
    }

    [HttpPost("providers/{id:guid}/tariffs")]
    [RequireSession(UserRoles.Admin)]
    public async Task<IActionResult> SetTariffs(Guid id, [FromForm] Guid[]? tariffScheduleIds, CancellationToken cancellationToken)
    {
        using var response = await Api().PutAsJsonAsync($"/api/insurance/providers/{id}/tariffs", new SetProviderTariffsRequest(tariffScheduleIds), cancellationToken);
        if (response.IsSuccessStatusCode) TempData["SuccessMessage"] = "Tariffs saved. Claims that were filed already stay as they are.";
        else TempData["Error"] = await ApiErrorAsync(response, "The tariffs could not be saved.", cancellationToken);
        return RedirectToAction(nameof(Providers));
    }

    [HttpPost("patient/{id:guid}/plan")]
    public async Task<IActionResult> SetPlan(Guid id, [FromForm] Guid patientId, [FromForm] string? plan, CancellationToken cancellationToken)
    {
        using var response = await Api().PutAsJsonAsync($"/api/insurance/patient/{id}/plan", new SetInsurancePlanRequest(plan), cancellationToken);
        if (response.IsSuccessStatusCode) TempData["SuccessMessage"] = "Plan saved.";
        else TempData["Error"] = await ApiErrorAsync(response, "The plan could not be saved.", cancellationToken);
        return RedirectToAction(nameof(PatientCoverage), new { patientId });
    }

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> PatientCoverage(Guid patientId, CancellationToken cancellationToken)
    {
        var client = Api();
        var coverage = await client.GetFromJsonAsync<IReadOnlyList<PatientInsuranceResponse>>(
            $"/api/insurance/patient/{patientId}", cancellationToken) ?? [];
        var providers = await client.GetFromJsonAsync<IReadOnlyList<InsuranceProviderResponse>>(
            "/api/insurance/providers?activeOnly=true", cancellationToken) ?? [];

        ViewBag.PatientId = patientId;
        ViewBag.Providers = providers;
        ViewData["Title"] = "Patient Coverage";
        ViewData["ActivePage"] = "Insurance";
        return View(coverage);
    }

    [HttpPost("patient/add")]
    public async Task<IActionResult> AddPatientInsurance(AddPatientInsuranceRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        using var response = await client.PostAsJsonAsync("/api/insurance/patient", request, cancellationToken);
        if (!response.IsSuccessStatusCode) TempData["Error"] = await ApiErrorAsync(response, "The coverage could not be added.", cancellationToken);
        return RedirectToAction(nameof(PatientCoverage), new { patientId = request.PatientId });
    }

    [HttpPost("patient/{id:guid}/set-primary")]
    public async Task<IActionResult> SetPrimary(Guid id, [FromForm] Guid patientId, CancellationToken cancellationToken)
    {
        var client = Api();
        await client.PatchAsync($"/api/insurance/patient/{id}/set-primary", null, cancellationToken);
        return RedirectToAction(nameof(PatientCoverage), new { patientId });
    }

    [HttpPost("patient/{id:guid}/delete")]
    public async Task<IActionResult> DeletePatientInsurance(Guid id, [FromForm] Guid patientId, CancellationToken cancellationToken)
    {
        var client = Api();
        await client.DeleteAsync($"/api/insurance/patient/{id}", cancellationToken);
        return RedirectToAction(nameof(PatientCoverage), new { patientId });
    }

}
