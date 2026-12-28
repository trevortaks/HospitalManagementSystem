using HospitalMS.Business.Models;
using HospitalMS.Common.Time;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

/// <summary>Choices for the search boxes and dependent lists in forms (see wwwroot/js/search-pick.js).</summary>
[Route("pick-lists")]
[RequireSession]
public sealed class PickListsController(IHttpClientFactory f, HospitalClock clock) : AppController(f)
{
    [HttpGet("patients")]
    public async Task<IActionResult> Patients(string? q, CancellationToken cancellationToken)
    {
        var patients = await Api().GetFromJsonAsync<IReadOnlyList<PatientSearchResult>>(
            $"/api/pick-lists/patients{BuildQueryString(("q", q))}", cancellationToken) ?? [];
        return Json(patients.Select(p => new
        {
            id = p.Id,
            label = PatientPicker.LabelFor(p),
            detail = $"Born {p.DateOfBirth.ToString(clock.DateFormat)}"
        }));
    }

    [HttpGet("stock-items")]
    public Task<IActionResult> StockItems(string? q, CancellationToken cancellationToken) => PickAsync<InventoryItemResponse>("/api/inventory/items/search", ActiveState.Active, q,
        i => new { id = i.Id, label = $"{i.Name} ({i.Code})", detail = $"Counted in {i.Unit} · {i.CurrentStock} in stock", data = new { cost = i.UnitCost } }, cancellationToken);

    [HttpGet("medications")]
    public Task<IActionResult> Medications(string? q, CancellationToken cancellationToken) => PickAsync<MedicationResponse>("/api/medications/search", ActiveState.Active, q,
        m => new { id = m.Id, label = MedicationLabel(m), detail = m.IsControlled ? "Controlled substance" : null, data = new { controlled = m.IsControlled } }, cancellationToken);

    [HttpGet("suppliers")]
    public Task<IActionResult> Suppliers(string? q, CancellationToken cancellationToken) => PickAsync<SupplierResponse>("/api/suppliers/search", ActiveState.Active, q,
        s => new { id = s.Id, label = s.Name, detail = s.ContactName }, cancellationToken);

    [HttpGet("equipment")]
    public Task<IActionResult> Equipment(string? q, CancellationToken cancellationToken) => PickAsync<EquipmentResponse>("/api/facilities/equipment/search", null, q,
        e => new { id = e.Id, label = $"{e.Name} ({e.Code})", detail = e.LocationRoomName }, cancellationToken);

    [HttpGet("employees")]
    public Task<IActionResult> Employees(string? q, CancellationToken cancellationToken) => PickAsync<EmployeeRecordResponse>("/api/hr/employees/search", EmployeeFilter.Current, q,
        e => new { id = e.Id, label = $"{e.FullName} ({e.EmployeeNumber})", detail = e.JobTitle }, cancellationToken);

    /// <summary>The first matches of a list's own search, so a form offers what the list would find.</summary>
    private async Task<IActionResult> PickAsync<T>(string url, string? status, string? q, Func<T, object> show, CancellationToken cancellationToken)
    {
        var page = await Api().GetFromJsonAsync<PagedResult<T>>(url + BuildQueryString(("text", q), ("status", status), ("pageSize", "20")), cancellationToken);
        return Json(page!.Items.Select(show));
    }

    [HttpGet("encounters")]
    public async Task<IActionResult> Encounters(Guid patientId, CancellationToken cancellationToken)
    {
        var encounters = await Api().GetFromJsonAsync<IReadOnlyList<EncounterChoice>>(
            $"/api/pick-lists/patients/{patientId}/encounters", cancellationToken) ?? [];
        return Json(encounters.Select(e => new
        {
            id = e.Id,
            label = $"{e.StartedAtUtc.ToString(clock.DateTimeFormat)} · {e.EncounterType} · {e.DoctorName}{(e.IsClosed ? " (closed)" : "")}"
        }));
    }

    [HttpGet("appointments")]
    public async Task<IActionResult> Appointments(Guid patientId, CancellationToken cancellationToken)
    {
        // The latest hundred: an encounter is not begun for an older one.
        var appointments = await Api().GetFromJsonAsync<PagedResult<AppointmentResponse>>($"/api/appointments/search?patientId={patientId}&pageSize=100", cancellationToken);
        return Json(appointments!.Items.Select(a => new
        {
            id = a.Id,
            label = $"{a.ScheduledAtUtc.ToString(clock.DateTimeFormat)} · {a.Type} · {a.DoctorName} ({a.Status})"
        }));
    }
}
