using HospitalMS.Business.Models;
using HospitalMS.Web.Documents;
using HospitalMS.Web.Filters;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("encounters")]
[RequireSession]
public sealed class EncountersController(IHttpClientFactory f) : AppController(f)
{

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] ListQuery query, [FromQuery] Guid? doctorId, CancellationToken cancellationToken)
    {
        var client = Api();
        if (query.PatientId is { } patientId)
            ViewBag.Patient = await client.GetFromJsonAsync<PatientResponse>($"/api/patients/{patientId}", cancellationToken);
        return View(await GetPageAsync<EncounterResponse>(client, "/api/encounters/search", query, cancellationToken, ("doctorId", doctorId?.ToString())));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        var encounter = await client.GetFromJsonAsync<EncounterResponse>(
            $"/api/encounters/{id}", cancellationToken);

        if (encounter is null) return NotFound();
        // The encounter of a hospital stay ends with the stay, not on this page.
        var stays = await GetIfAllowedAsync<Guid[]>(client, $"/api/inpatients/by-encounter/{id}", cancellationToken) ?? [];
        ViewBag.AdmissionId = stays.Length > 0 ? stays[0] : (Guid?)null;
        return View(encounter);
    }

    /// <summary>What the patient may take home; the same notes the patient portal shows.</summary>
    [HttpGet("{id:guid}/summary")]
    public async Task<IActionResult> Summary(Guid id, CancellationToken cancellationToken) =>
        View(await Api().GetFromJsonAsync<EncounterResponse>($"/api/encounters/{id}", cancellationToken));

    [HttpGet("{id:guid}/summary/pdf")]
    public async Task<IActionResult> SummaryPdf(Guid id, CancellationToken cancellationToken)
    {
        var encounter = (await Api().GetFromJsonAsync<EncounterResponse>($"/api/encounters/{id}", cancellationToken))!;
        return await PdfAsync($"visit-summary-{encounter.PatientMrn}", x => ClinicalDocuments.VisitSummary(x, encounter), cancellationToken);
    }

    [HttpGet("create")]
    public async Task<IActionResult> Create([FromQuery] Guid? patientId, [FromQuery] Guid? appointmentId, CancellationToken cancellationToken)
    {
        var client = Api();

        // Ordering from an appointment opens its encounter, so continue that one instead of starting a second.
        if (appointmentId.HasValue)
        {
            var open = await client.GetFromJsonAsync<IReadOnlyList<EncounterResponse>>(
                $"/api/encounters?isClosed=false&appointmentId={appointmentId}", cancellationToken) ?? [];
            if (open.Count > 0) return RedirectToAction("Detail", new { id = open[0].Id });
        }

        var users = await GetStaffAsync(client, cancellationToken);

        ViewBag.PatientPicker = await GetPatientPickerAsync(client, patientId, cancellationToken);
        ViewBag.Doctors = users.Where(u => u.Role == "Doctor").ToList();

        return View(new CreateEncounterRequest(
            patientId ?? Guid.Empty,
            Guid.Empty,
            "Outpatient",
            appointmentId));
    }

    [HttpPost("create")]
    public async Task<IActionResult> Create(CreateEncounterRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PostAsJsonAsync("/api/encounters", request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, "Failed to create encounter.");
            var users = await GetStaffAsync(client, cancellationToken);
            ViewBag.PatientPicker = await GetPatientPickerAsync(client, request.PatientId, cancellationToken);
            ViewBag.Doctors = users.Where(u => u.Role == "Doctor").ToList();
            return View(request);
        }

        var created = await response.Content.ReadFromJsonAsync<EncounterResponse>(cancellationToken);
        return RedirectToAction("Detail", new { id = created!.Id });
    }

    [HttpGet("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        var encounter = await client.GetFromJsonAsync<EncounterResponse>(
            $"/api/encounters/{id}", cancellationToken);

        if (encounter is null) return NotFound();

        ViewBag.Encounter = encounter;
        return View(new UpdateEncounterRequest(
            encounter.EncounterType,
            encounter.ChiefComplaint,
            encounter.HistoryOfPresentIllness,
            encounter.Examination,
            encounter.Assessment,
            encounter.Plan,
            encounter.FollowUpNotes));
    }

    [HttpPost("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, UpdateEncounterRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PutAsJsonAsync($"/api/encounters/{id}", request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, "Failed to update encounter.");
            var encounter = await client.GetFromJsonAsync<EncounterResponse>($"/api/encounters/{id}", cancellationToken);
            ViewBag.Encounter = encounter;
            return View(request);
        }

        return RedirectToAction("Detail", new { id });
    }

    [HttpPost("{id:guid}/diagnoses")]
    public async Task<IActionResult> AddDiagnosis(Guid id, AddDiagnosisRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.IcdCode) || string.IsNullOrWhiteSpace(request.Description))
        {
            TempData["Error"] = "ICD code and description are both required.";
            return RedirectToAction("Detail", new { id });
        }

        var client = Api();
        var response = await client.PostAsJsonAsync($"/api/encounters/{id}/diagnoses",
            request with { IcdCode = request.IcdCode.Trim().ToUpperInvariant(), Description = request.Description.Trim() },
            cancellationToken);

        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = "Diagnosis added.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "Failed to add diagnosis.", cancellationToken);

        return RedirectToAction("Detail", new { id });
    }

    [HttpPost("{id:guid}/diagnoses/{diagnosisId:guid}/delete")]
    public async Task<IActionResult> RemoveDiagnosis(Guid id, Guid diagnosisId, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.DeleteAsync($"/api/encounters/{id}/diagnoses/{diagnosisId}", cancellationToken);

        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = "Diagnosis removed.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "Failed to remove diagnosis.", cancellationToken);

        return RedirectToAction("Detail", new { id });
    }

    [HttpPost("{id:guid}/vitals")]
    public async Task<IActionResult> AddVitals(Guid id, [FromForm] AddVitalsRequest request, CancellationToken cancellationToken)
    {
        if (request is { HeightCm: null, WeightKg: null, TemperatureCelsius: null, BloodPressureSystolic: null,
                         BloodPressureDiastolic: null, HeartRateBpm: null, RespiratoryRate: null, OxygenSaturationPct: null })
        {
            TempData["Error"] = "Enter at least one measurement.";
            return RedirectToAction("Detail", new { id });
        }

        var client = Api();
        var response = await client.PostAsJsonAsync($"/api/encounters/{id}/vitals", request, cancellationToken);

        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = "Vitals recorded.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "Failed to record vitals.", cancellationToken);

        return RedirectToAction("Detail", new { id });
    }

    [HttpPost("{id:guid}/close")]
    public async Task<IActionResult> Close(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        using var response = await client.PostAsync($"/api/encounters/{id}/close", null, cancellationToken);

        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = (await response.Content.ReadFromJsonAsync<EncounterResponse>(cancellationToken))?.AppointmentId is null
                ? "Encounter closed."
                : "Encounter closed and appointment completed.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "The encounter could not be closed.", cancellationToken);

        return RedirectToAction("Detail", new { id });
    }

}
