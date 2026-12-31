using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Business.Models;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("patients")]
[RequireSession]
public sealed class PatientsController(IHttpClientFactory f, HospitalClock clock) : AppController(f)
{

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] ListQuery query, CancellationToken cancellationToken) =>
        View(await GetPageAsync<PatientResponse>(Api(), "/api/patients/page", query, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();

        var patientTask = client.GetFromJsonAsync<PatientResponse>($"/api/patients/{id}", cancellationToken);
        var countsTask = client.GetFromJsonAsync<PatientRecordCounts>($"/api/patients/{id}/counts", cancellationToken);
        var appointmentsTask = GetRecordsAsync(client, id, PatientRecordPart.Appointments, cancellationToken);
        await Task.WhenAll(patientTask, countsTask, appointmentsTask);

        ViewData["ActivePage"] = "Patients";
        return View(new PatientDetailViewModel { Patient = (await patientTask)!, Counts = (await countsTask)!, Appointments = (await appointmentsTask)! });
    }

    /// <summary>What a tab of the patient page shows. The API decides who may read it.</summary>
    [HttpGet("{id:guid}/records/{part}")]
    public async Task<IActionResult> Records(Guid id, string part, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return await GetRecordsAsync(Api(), id, part, cancellationToken) is { } records ? PartialView("_Records", records) : NotFound();
    }

    /// <summary>The latest few of one part of the record; null when there is no such part, or it is not for this role.</summary>
    private static async Task<PatientRecords?> GetRecordsAsync(HttpClient client, Guid id, string part, CancellationToken cancellationToken)
    {
        Task<PagedResult<T>?> Latest<T>(string url) => GetIfAllowedAsync<PagedResult<T>>(client, $"{url}?patientId={id}&pageSize=10", cancellationToken);
        object? page = part switch
        {
            PatientRecordPart.Appointments => await Latest<AppointmentResponse>("/api/appointments/search"),
            PatientRecordPart.Encounters => await Latest<EncounterResponse>("/api/encounters/search"),
            PatientRecordPart.Prescriptions => await Latest<PrescriptionResponse>("/api/prescriptions/search"),
            PatientRecordPart.LabOrders => await Latest<LabOrderResponse>("/api/lab-orders/search"),
            PatientRecordPart.Imaging => await Latest<ImagingRequestResponse>("/api/imaging-requests/search"),
            PatientRecordPart.Invoices => await Latest<InvoiceResponse>("/api/invoices/search"),
            _ => null
        };
        return page is null ? null : new PatientRecords(id, part, page);
    }

    [HttpGet("{id:guid}/timeline")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist)]
    public async Task<IActionResult> Timeline(Guid id, string? type, DateOnly? from, DateOnly? to, DateTime? before, CancellationToken cancellationToken)
    {
        var client = Api();
        var timeline = client.GetFromJsonAsync<PatientTimeline>(
            $"/api/patients/{id}/timeline{TimelineQuery(clock, type, from, to, before)}", cancellationToken);
        var patient = (await client.GetFromJsonAsync<PatientResponse>($"/api/patients/{id}", cancellationToken))!;
        return View(new TimelinePage((await timeline)!, id, $"{patient.FirstName} {patient.LastName}", type, from, to));
    }

    /// <param name="walkIn">Back to the walk-in form of reception once the patient is registered.</param>
    [HttpGet("create")]
    public IActionResult Create(bool walkIn = false) => View(new CreatePatientRequest(null, string.Empty, string.Empty, DateTime.Today, string.Empty));

    [HttpPost("create")]
    public async Task<IActionResult> Create(CreatePatientRequest request, CancellationToken cancellationToken, bool walkIn = false)
    {
        var client = Api();
        var response = await client.PostAsJsonAsync("/api/patients", request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, await ApiErrorAsync(response, "Failed to create patient.", cancellationToken));
            return View(request);
        }

        var patient = (await response.Content.ReadFromJsonAsync<PatientResponse>(cancellationToken))!;
        TempData["SuccessMessage"] = $"Patient record created. The medical record number is {patient.MedicalRecordNumber}.";
        if (walkIn)
            return RedirectToAction("Reception", "Visits", new { walkIn = patient.Id });
        return RedirectToAction("Index");
    }

    [HttpGet("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        var patient = await client.GetFromJsonAsync<PatientResponse>(
            $"/api/patients/{id}", cancellationToken);

        if (patient is null)
            return NotFound();

        return View(new UpdatePatientRequest(
            patient.FirstName, patient.LastName, patient.DateOfBirth, patient.Email,
            patient.PhoneNumber, patient.Gender, patient.BloodGroup,
            patient.AddressLine1, patient.AddressLine2, patient.City, patient.State,
            patient.PostalCode, patient.Country,
            patient.EmergencyContactName, patient.EmergencyContactPhone,
            patient.EmergencyContactRelationship, patient.EmergencyContactEmail,
            patient.Allergies, patient.ChronicConditions, patient.Notes, patient.EmailsAllowed, patient.SmsAllowed));
    }

    [HttpPost("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, UpdatePatientRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PutAsJsonAsync($"/api/patients/{id}", request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, "Failed to update patient.");
            return View(request);
        }

        TempData["SuccessMessage"] = "Patient record updated.";
        return RedirectToAction("Index");
    }

    [HttpPost("{id:guid}/delete")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        await client.DeleteAsync($"/api/patients/{id}", cancellationToken);
        TempData["SuccessMessage"] = "Patient record deleted.";
        return RedirectToAction("Index");
    }

}
