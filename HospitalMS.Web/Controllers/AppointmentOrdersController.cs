using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

/// <summary>
/// The consultation page of one appointment: encounter notes, lab tests, imaging and prescriptions.
/// The encounter is opened when the consultation starts, or else with the first order.
/// </summary>
[Route("appointments/{id:guid}/orders")]
[RequireSession(UserRoles.Admin, UserRoles.Doctor)]
public sealed class AppointmentOrdersController(IHttpClientFactory f) : AppController(f)
{
    [HttpGet]
    public async Task<IActionResult> Index(Guid id, CancellationToken ct)
    {
        var client = Api();
        var appointment = await client.GetFromJsonAsync<AppointmentResponse>($"/api/appointments/{id}", ct);
        if (appointment is null) return NotFound();

        var patient     = client.GetFromJsonAsync<PatientResponse>($"/api/patients/{appointment.PatientId}", ct);
        var panels      = ListAsync<LabOrderPanelResponse>(client, "/api/lab-panels?activeOnly=true", ct);
        var medications = ListAsync<MedicationResponse>(client, "/api/medications?activeOnly=true", ct);
        var encounters  = await ListAsync<EncounterResponse>(client, $"/api/encounters?appointmentId={id}", ct);

        var labs = new List<LabOrderResponse>();
        var imaging = new List<ImagingRequestResponse>();
        var prescriptions = new List<PrescriptionResponse>();
        foreach (var encounter in encounters)
        {
            labs.AddRange(await ListAsync<LabOrderResponse>(client, $"/api/lab-orders?encounterId={encounter.Id}", ct));
            imaging.AddRange(await ListAsync<ImagingRequestResponse>(client, $"/api/imaging-requests?encounterId={encounter.Id}", ct));
            prescriptions.AddRange(await ListAsync<PrescriptionResponse>(client, $"/api/prescriptions?encounterId={encounter.Id}", ct));
        }

        return View(new AppointmentOrdersViewModel
        {
            Appointment     = appointment,
            Patient         = await patient,
            Encounter       = encounters.FirstOrDefault(e => !e.IsClosed),
            Panels          = await panels,
            Medications     = await medications,
            LabOrders       = labs,
            ImagingRequests = imaging,
            Prescriptions   = prescriptions
        });
    }

    [HttpPost("notes/{encounterId:guid}")]
    public async Task<IActionResult> SaveNotes(Guid id, Guid encounterId, [FromForm] UpdateEncounterRequest request, CancellationToken ct)
    {
        using var response = await Api().PutAsJsonAsync($"/api/encounters/{encounterId}", request, ct);
        var error = response.IsSuccessStatusCode ? null : await ApiErrorAsync(response, "The notes could not be saved.", ct);

        // consultation.js saves unsaved notes this way before it submits an order.
        if (Request.Headers.XRequestedWith == "fetch")
            return error is null ? NoContent() : BadRequest(error);

        if (error is null) TempData["SuccessMessage"] = "Notes saved.";
        else TempData["Error"] = error;
        return RedirectToAction(nameof(Index), new { id });
    }

    [HttpPost("lab")]
    public Task<IActionResult> OrderLab(Guid id, [FromForm] Guid[] panelIds, [FromForm] string priority, [FromForm] string? notes, CancellationToken ct) =>
        SubmitAsync(id, "/api/lab-orders",
            panelIds.Length == 0 ? "Select at least one lab test." : null,
            (encounter, doctorId) => panelIds.Distinct().Select(panelId =>
                new CreateLabOrderRequest(encounter.Id, encounter.PatientId, doctorId, panelId, priority, notes)),
            "Lab tests ordered.", ct);

    [HttpPost("imaging")]
    public Task<IActionResult> OrderImaging(Guid id, [FromForm] string? modality, [FromForm] string? bodyPart,
        [FromForm] string? clinicalIndication, [FromForm] string priority, CancellationToken ct) =>
        SubmitAsync<CreateImagingRequestRequest>(id, "/api/imaging-requests",
            string.IsNullOrWhiteSpace(modality) ? "Select the type of imaging." : null,
            (encounter, doctorId) =>
                [new CreateImagingRequestRequest(encounter.Id, encounter.PatientId, doctorId, modality!, bodyPart, clinicalIndication, priority)],
            "Imaging requested.", ct);

    [HttpPost("prescription")]
    public Task<IActionResult> Prescribe(Guid id, [FromForm] Guid? medicationId, [FromForm] string? dose, [FromForm] string? frequency,
        [FromForm] int? durationDays, [FromForm] string? instructions, CancellationToken ct) =>
        SubmitAsync<CreatePrescriptionRequest>(id, "/api/prescriptions",
            medicationId is null || string.IsNullOrWhiteSpace(dose) || string.IsNullOrWhiteSpace(frequency)
                ? "Medication, dose and frequency are all required." : null,
            (encounter, doctorId) =>
                [new CreatePrescriptionRequest(encounter.Id, encounter.PatientId, doctorId, medicationId!.Value, dose!, frequency!, durationDays, instructions)],
            "Prescription issued.", ct);

    private async Task<IActionResult> SubmitAsync<TRequest>(Guid id, string url, string? invalid,
        Func<EncounterResponse, Guid, IEnumerable<TRequest>> build, string success, CancellationToken ct)
    {
        var error = invalid ?? await SendAsync(id, url, build, ct);
        if (error is null) TempData["SuccessMessage"] = success;
        else TempData["Error"] = error;
        return RedirectToAction(nameof(Index), new { id });
    }

    /// <summary>Sends the orders; null when all were accepted, otherwise what went wrong.</summary>
    private async Task<string?> SendAsync<TRequest>(Guid id, string url,
        Func<EncounterResponse, Guid, IEnumerable<TRequest>> build, CancellationToken ct)
    {
        var client = Api();
        using var opened = await client.PostAsync($"/api/encounters/for-appointment/{id}", null, ct);
        if (!opened.IsSuccessStatusCode)
            return await ApiErrorAsync(opened, "The encounter for this appointment could not be opened.", ct);
        var encounter = (await opened.Content.ReadFromJsonAsync<EncounterResponse>(ct))!;

        // A doctor orders in their own name; an admin on behalf of the attending doctor.
        var doctorId = HttpContext.Session.GetString("role") == UserRoles.Doctor
            ? Guid.Parse(HttpContext.Session.GetString("userId")!)
            : encounter.AttendingDoctorId;

        var sent = 0;
        foreach (var request in build(encounter, doctorId))
        {
            using var response = await client.PostAsJsonAsync(url, request, ct);
            if (!response.IsSuccessStatusCode)
            {
                var error = await ApiErrorAsync(response, "The order could not be saved.", ct);
                return sent == 0 ? error : $"Only the first {sent} were ordered. {error}";
            }
            sent++;
        }
        return null;
    }

    private static async Task<IReadOnlyList<T>> ListAsync<T>(HttpClient client, string url, CancellationToken ct) =>
        await client.GetFromJsonAsync<IReadOnlyList<T>>(url, ct) ?? [];
}
