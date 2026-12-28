using HospitalMS.Business.Models;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("prescriptions")]
[RequireSession]
public sealed class PrescriptionsController(IHttpClientFactory f) : AppController(f)
{

    [HttpGet]
    public async Task<IActionResult> Index(
        [FromQuery] Guid? patientId,
        [FromQuery] Guid? encounterId,
        CancellationToken cancellationToken)
    {
        var client = Api();
        var qs = BuildQueryString(("patientId", patientId?.ToString()), ("encounterId", encounterId?.ToString()));
        var prescriptions = await client.GetFromJsonAsync<IReadOnlyList<PrescriptionResponse>>(
            $"/api/prescriptions{qs}", cancellationToken) ?? [];

        if (patientId.HasValue)
        {
            var patient = await client.GetFromJsonAsync<PatientResponse>($"/api/patients/{patientId}", cancellationToken);
            ViewBag.Patient = patient;
        }

        ViewBag.PatientId = patientId;
        ViewBag.EncounterId = encounterId;
        return View(prescriptions);
    }

    [HttpGet("queue")]
    public async Task<IActionResult> Queue(CancellationToken cancellationToken)
    {
        var client = Api();
        var prescriptions = await client.GetFromJsonAsync<IReadOnlyList<PrescriptionResponse>>(
            "/api/prescriptions?status=Active", cancellationToken) ?? [];
        return View(prescriptions);
    }

    [HttpGet("create")]
    public async Task<IActionResult> Create(
        [FromQuery] Guid? encounterId,
        [FromQuery] Guid? patientId,
        CancellationToken cancellationToken)
    {
        var client = Api();
        return await CreateFormAsync(client,
            new CreatePrescriptionRequest(encounterId ?? Guid.Empty, patientId ?? Guid.Empty, CurrentUserId(),
                Guid.Empty, string.Empty, string.Empty),
            await GetEncounterPickerAsync(client, encounterId, patientId, cancellationToken),
            cancellationToken);
    }

    [HttpPost("create")]
    public async Task<IActionResult> Create(CreatePrescriptionRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var picker = await GetEncounterPickerAsync(client, request.EncounterId, null, cancellationToken);
        if (picker.Selected is not { } encounter)
        {
            AddEncounterError();
            return await CreateFormAsync(client, request, picker, cancellationToken);
        }

        request = request with { PatientId = encounter.PatientId };
        var response = await client.PostAsJsonAsync("/api/prescriptions", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, "Failed to create prescription.");
            return await CreateFormAsync(client, request, picker, cancellationToken);
        }

        TempData["SuccessMessage"] = "Prescription created.";
        return RedirectToAction(nameof(Index), new { patientId = request.PatientId });
    }

    private async Task<IActionResult> CreateFormAsync(
        HttpClient client, CreatePrescriptionRequest request, EncounterPicker picker, CancellationToken cancellationToken)
    {
        ViewBag.Medications = await client.GetFromJsonAsync<IReadOnlyList<MedicationResponse>>(
            "/api/medications?activeOnly=true", cancellationToken) ?? [];
        ViewBag.Doctors = await GetUsersOrSelfAsync(client, cancellationToken, "Doctor");
        ViewBag.EncounterPicker = picker;
        return View(nameof(Create), request);
    }

    [HttpPost("{id:guid}/dispense")]
    public async Task<IActionResult> Dispense(Guid id, [FromForm] int QuantityDispensed, CancellationToken cancellationToken)
    {
        var client = Api();
        var request = new DispensePrescriptionRequest(QuantityDispensed, CurrentUserId());
        var response = await client.PatchAsJsonAsync($"/api/prescriptions/{id}/dispense", request, cancellationToken);
        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = "Prescription dispensed.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "Failed to dispense prescription.", cancellationToken);
        return RedirectToAction(nameof(Queue));
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, Guid? patientId, CancellationToken cancellationToken)
    {
        var client = Api();
        await client.PatchAsync($"/api/prescriptions/{id}/cancel", null, cancellationToken);
        return RedirectToAction(nameof(Index), new { patientId });
    }


}
