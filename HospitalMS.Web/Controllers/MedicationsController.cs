using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("medications")]
[RequireSession]
public sealed class MedicationsController(IHttpClientFactory f) : AppController(f)
{

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var client = Api();
        var meds = await client.GetFromJsonAsync<IReadOnlyList<MedicationResponse>>(
            "/api/medications", cancellationToken) ?? [];
        return View(meds);
    }

    [HttpGet("create")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor)]
    public IActionResult Create() =>
        View(new CreateMedicationRequest(string.Empty, string.Empty));

    [HttpPost("create")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Create(CreateMedicationRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PostAsJsonAsync("/api/medications", request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, "Failed to create medication.");
            return View(request);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:guid}/edit")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        var med = await client.GetFromJsonAsync<MedicationResponse>($"/api/medications/{id}", cancellationToken);
        if (med is null) return NotFound();

        ViewBag.MedicationId = id;
        return View(new UpdateMedicationRequest(
            med.GenericName, med.Form, med.BrandName, med.Strength,
            med.RouteOfAdministration, med.IsControlled, med.IsActive));
    }

    [HttpPost("{id:guid}/edit")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Edit(Guid id, UpdateMedicationRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PutAsJsonAsync($"/api/medications/{id}", request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, "Failed to update medication.");
            ViewBag.MedicationId = id;
            return View(request);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:guid}/toggle-active")]
    public async Task<IActionResult> ToggleActive(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        await client.PatchAsync($"/api/medications/{id}/toggle-active", null, cancellationToken);
        return RedirectToAction(nameof(Index));
    }

}
