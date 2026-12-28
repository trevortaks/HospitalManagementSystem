using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("appointments")]
[RequireSession]
public sealed class AppointmentsController(IHttpClientFactory f) : AppController(f)
{

    [HttpGet]
    public async Task<IActionResult> Index(
        [FromQuery] Guid? patientId,
        [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        var client = Api();
        var qs = BuildQueryString(("patientId", patientId?.ToString()), ("status", status));
        var appointments = await client.GetFromJsonAsync<IReadOnlyList<AppointmentResponse>>(
            $"/api/appointments{qs}", cancellationToken) ?? [];

        ViewBag.PatientId = patientId;
        ViewBag.StatusFilter = status;
        return View(appointments);
    }

    [HttpGet("create")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var client = Api();
        var patients = await client.GetFromJsonAsync<IReadOnlyList<PatientResponse>>(
            "/api/patients", cancellationToken) ?? [];
        var users = await GetStaffAsync(client, cancellationToken);

        ViewBag.Patients = patients;
        ViewBag.Doctors = users.Where(u => u.Role == "Doctor").ToList();
        return View(new CreateAppointmentRequest(Guid.Empty, Guid.Empty, DateTime.Today.AddHours(9)));
    }

    [HttpPost("create")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Create(CreateAppointmentRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PostAsJsonAsync("/api/appointments", request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, "Failed to create appointment.");
            var patients = await client.GetFromJsonAsync<IReadOnlyList<PatientResponse>>("/api/patients", cancellationToken) ?? [];
            var users = await GetStaffAsync(client, cancellationToken);
            ViewBag.Patients = patients;
            ViewBag.Doctors = users.Where(u => u.Role == "Doctor").ToList();
            return View(request);
        }

        TempData["SuccessMessage"] = "Appointment scheduled.";
        return RedirectToAction("Index");
    }

    [HttpGet("{id:guid}/edit")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        var appointment = await client.GetFromJsonAsync<AppointmentResponse>(
            $"/api/appointments/{id}", cancellationToken);

        if (appointment is null) return NotFound();

        var patients = await client.GetFromJsonAsync<IReadOnlyList<PatientResponse>>("/api/patients", cancellationToken) ?? [];
        var users = await GetStaffAsync(client, cancellationToken);

        ViewBag.Patients = patients;
        ViewBag.Doctors = users.Where(u => u.Role == "Doctor").ToList();
        ViewBag.Appointment = appointment;
        ViewBag.AppointmentId = id;

        return View(new UpdateAppointmentRequest(
            appointment.ScheduledAtUtc, appointment.DurationMinutes,
            appointment.Type, appointment.Reason, appointment.Notes));
    }

    [HttpPost("{id:guid}/edit")]
    [RequireSession(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Edit(Guid id, UpdateAppointmentRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PutAsJsonAsync($"/api/appointments/{id}", request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            ModelState.AddModelError(string.Empty, "Failed to update appointment.");
            var patients = await client.GetFromJsonAsync<IReadOnlyList<PatientResponse>>("/api/patients", cancellationToken) ?? [];
            var users = await GetStaffAsync(client, cancellationToken);
            ViewBag.Patients = patients;
            ViewBag.Doctors = users.Where(u => u.Role == "Doctor").ToList();
            ViewBag.AppointmentId = id;
            return View(request);
        }

        TempData["SuccessMessage"] = "Appointment updated.";
        return RedirectToAction("Index");
    }

    [HttpPost("{id:guid}/vitals")]
    public async Task<IActionResult> RecordVitals(Guid id, [FromForm] RecordAppointmentVitalsRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PostAsJsonAsync($"/api/appointments/{id}/vitals", request, cancellationToken);

        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = "Vitals recorded.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "Failed to record vitals.", cancellationToken);

        var returnUrl = Request.Form["returnUrl"].FirstOrDefault();
        return Redirect(string.IsNullOrEmpty(returnUrl) ? "/appointments" : returnUrl);
    }

    [HttpPost("{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, string status, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PatchAsJsonAsync($"/api/appointments/{id}/status",
            new PatchAppointmentStatusRequest(status), cancellationToken);

        if (response.IsSuccessStatusCode && status == "InProgress")
            return RedirectToAction("Index", "AppointmentOrders", new { id });

        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = $"Appointment marked {StatusLabel(status)}.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "Failed to update appointment status.", cancellationToken);

        var returnUrl = Request.Form["returnUrl"].FirstOrDefault();
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : RedirectToAction("Index");
    }

    private static string StatusLabel(string status) => status switch
    {
        "InProgress" => "in progress",
        "NoShow"     => "no-show",
        _            => status.ToLowerInvariant()
    };

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, string? reason, CancellationToken cancellationToken)
    {
        var client = Api();
        await client.PatchAsJsonAsync($"/api/appointments/{id}/cancel",
            new CancelAppointmentRequest(reason), cancellationToken);
        TempData["SuccessMessage"] = "Appointment cancelled.";
        return RedirectToAction("Index");
    }


}
