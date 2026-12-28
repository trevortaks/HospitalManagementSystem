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
        var appointments = await Api().GetFromJsonAsync<IReadOnlyList<AppointmentResponse>>(
            $"/api/appointments?patientId={patientId}", cancellationToken) ?? [];
        return Json(appointments.OrderByDescending(a => a.ScheduledAtUtc).Select(a => new
        {
            id = a.Id,
            label = $"{a.ScheduledAtUtc.ToString(clock.DateTimeFormat)} · {a.Type} · {a.DoctorName} ({a.Status})"
        }));
    }
}
