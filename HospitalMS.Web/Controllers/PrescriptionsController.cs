using HospitalMS.Data.Persistence.Entities;
using System.Net;
using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Documents;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("prescriptions")]
[RequireSession]
public sealed class PrescriptionsController(IHttpClientFactory f) : AppController(f)
{

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] ListQuery query, CancellationToken cancellationToken)
    {
        var client = Api();
        if (query.PatientId is { } patientId)
            ViewBag.Patient = await GetIfAllowedAsync<PatientResponse>(client, $"/api/patients/{patientId}", cancellationToken);
        return View(await GetPageAsync<PrescriptionResponse>(client, "/api/prescriptions/search", query, cancellationToken));
    }

    [HttpGet("queue")]
    [RequireSession(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> Queue([FromQuery] ListQuery query, CancellationToken cancellationToken) =>
        View(await GetPageAsync<PrescriptionResponse>(Api(), "/api/prescriptions/search", query with { Status = PrescriptionStatus.Active }, cancellationToken));

    [HttpGet("{id:guid}/print")]
    public async Task<IActionResult> Print(Guid id, CancellationToken cancellationToken) =>
        View(await Api().GetFromJsonAsync<PrescriptionResponse>($"/api/prescriptions/{id}", cancellationToken));

    [HttpGet("{id:guid}/pdf")]
    public async Task<IActionResult> Pdf(Guid id, CancellationToken cancellationToken)
    {
        var prescription = (await Api().GetFromJsonAsync<PrescriptionResponse>($"/api/prescriptions/{id}", cancellationToken))!;
        return await PdfAsync($"prescription-{prescription.PatientMrn}", x => ClinicalDocuments.Prescription(x, prescription), cancellationToken);
    }

    [HttpGet("create")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Create(
        [FromQuery] Guid? encounterId,
        [FromQuery] Guid? patientId,
        CancellationToken cancellationToken)
    {
        var client = Api();
        ViewBag.Doctors = await GetStaffAsync(client, cancellationToken, UserRoles.Doctor);
        ViewBag.PatientPicker = await GetPatientPickerAsync(client, patientId, cancellationToken);

        return View(new CreatePrescriptionRequest(
            encounterId ?? Guid.Empty,
            patientId ?? Guid.Empty,
            Guid.Empty, Guid.Empty,
            string.Empty, string.Empty));
    }

    [HttpPost("create")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Create(CreatePrescriptionRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PostAsJsonAsync("/api/prescriptions", request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, "Failed to create prescription.");
            ViewBag.PatientPicker = await GetPatientPickerAsync(client, request.PatientId, cancellationToken);
            using var medication = await client.GetAsync($"/api/medications/{request.MedicationId}", cancellationToken);
            if (medication.IsSuccessStatusCode) ViewBag.MedicationName = MedicationLabel((await medication.Content.ReadFromJsonAsync<MedicationResponse>(cancellationToken))!);
            else request = request with { MedicationId = Guid.Empty };
            ViewBag.Doctors = await GetStaffAsync(client, cancellationToken, UserRoles.Doctor);
            return View(request);
        }

        TempData["SuccessMessage"] = "Prescription created.";
        return RedirectToAction(nameof(Index), new { patientId = request.PatientId });
    }

    [HttpGet("{id:guid}/dispense")]
    [RequireSession(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> Dispense(Guid id, CancellationToken cancellationToken) =>
        await GetDispensingAsync(id, cancellationToken) is { } info ? View(new DispensePage(info)) : NotFound();

    /// <summary>Dispenses as the signed-in user.</summary>
    [HttpPost("{id:guid}/dispense")]
    [RequireSession(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> Dispense(
        Guid id, [FromForm] int quantityDispensed, [FromForm] Guid? batchId, [FromForm] string? shortageReason, CancellationToken cancellationToken)
    {
        var request = new DispensePrescriptionRequest(quantityDispensed, UserId!.Value, batchId, shortageReason);
        using var response = await Api().PatchAsJsonAsync($"/api/prescriptions/{id}/dispense", request, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            TempData["SuccessMessage"] = "Prescription dispensed.";
            return RedirectToAction(nameof(Queue));
        }

        // Shown on the form with the stock as it is now, so a short stock can be explained without starting again.
        var error = await ApiErrorAsync(response, "The prescription could not be dispensed.", cancellationToken);
        return await GetDispensingAsync(id, cancellationToken) is { } info
            ? View(new DispensePage(info, quantityDispensed, batchId, shortageReason, error))
            : NotFound();
    }

    private async Task<DispensingInfo?> GetDispensingAsync(Guid id, CancellationToken cancellationToken)
    {
        using var response = await Api().GetAsync($"/api/prescriptions/{id}/dispensing", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<DispensingInfo>(cancellationToken);
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, Guid? patientId, CancellationToken cancellationToken)
    {
        var client = Api();
        await client.PatchAsync($"/api/prescriptions/{id}/cancel", null, cancellationToken);
        return RedirectToAction(nameof(Index), new { patientId });
    }


}
