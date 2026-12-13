using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("appointments")]
[Authorize]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist)]
public sealed class AppointmentsController(
    IAppointmentService appointmentService,
    IPatientService patientService,
    IUserService userService) : AppController
{
    [HttpGet]
    public async Task<IActionResult> Index(
        [FromQuery] Guid? patientId,
        [FromQuery] string? status,
        [FromQuery] string? q, [FromQuery] int? page, CancellationToken cancellationToken)
    {
        var appointments = await appointmentService.GetPageAsync(patientId, null, status, q, new PageRequest(page), cancellationToken);

        ViewBag.PatientId = patientId;
        ViewBag.StatusFilter = status;
        return View(appointments);
    }

    [HttpGet("create")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        await LoadFormListsAsync(cancellationToken);
        return View(new CreateAppointmentRequest(Guid.Empty, Guid.Empty, DateTime.Today.AddHours(9)));
    }

    [HttpPost("create")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Create(CreateAppointmentRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => appointmentService.CreateAsync(request, cancellationToken), "Failed to create appointment.");
        if (!result.Ok)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadFormListsAsync(cancellationToken);
            return View(request);
        }

        TempData["SuccessMessage"] = "Appointment scheduled.";
        return RedirectToAction("Index");
    }

    [HttpGet("{id:guid}/edit")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var appointment = await appointmentService.GetByIdAsync(id, cancellationToken);
        if (appointment is null) return NotFound();

        await LoadFormListsAsync(cancellationToken);
        ViewBag.Appointment = appointment;
        ViewBag.AppointmentId = id;

        return View(new UpdateAppointmentRequest(
            appointment.ScheduledAtUtc, appointment.DurationMinutes,
            appointment.Type, appointment.Reason, appointment.Notes));
    }

    [HttpPost("{id:guid}/edit")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Edit(Guid id, UpdateAppointmentRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => appointmentService.UpdateAsync(id, request, cancellationToken), "Failed to update appointment.");
        if (!result.Ok)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadFormListsAsync(cancellationToken);
            ViewBag.AppointmentId = id;
            return View(request);
        }

        TempData["SuccessMessage"] = "Appointment updated.";
        return RedirectToAction("Index");
    }

    [HttpPost("{id:guid}/vitals")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Nurse, UserRoles.Doctor)]
    public async Task<IActionResult> RecordVitals(Guid id, [FromForm] RecordAppointmentVitalsRequest request, CancellationToken cancellationToken)
    {
        if (CurrentUserId is { } userId)
        {
            await RunWithToastAsync(
                () => appointmentService.RecordVitalsAsync(id, userId, request, cancellationToken),
                "Failed to record vitals.");
        }

        var returnUrl = Request.Form["returnUrl"].FirstOrDefault();
        return Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : Redirect("/appointments");
    }

    [HttpPost("{id:guid}/status")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> SetStatus(Guid id, string status, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(
            () => appointmentService.PatchStatusAsync(id, new PatchAppointmentStatusRequest(status), cancellationToken),
            "Failed to update appointment status.",
            $"Appointment marked {StatusLabel(status)}.");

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
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Cancel(Guid id, string? reason, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(
            () => appointmentService.CancelAsync(id, new CancelAppointmentRequest(reason), cancellationToken),
            "Failed to cancel appointment.",
            "Appointment cancelled.");
        return RedirectToAction("Index");
    }

    private async Task LoadFormListsAsync(CancellationToken cancellationToken)
    {
        ViewBag.Patients = await patientService.GetAllAsync(cancellationToken);
        var users = await userService.GetAllAsync(cancellationToken);
        ViewBag.Doctors = users.Where(u => u.Role is "Doctor" or "Administrator").ToList();
    }
}
