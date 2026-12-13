using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

/// <summary>
/// The patient portal. Every lookup is keyed by the signed-in user's own id, never by an
/// id from the request, so a patient can only see and book for their own record.
/// </summary>
[Route("portal")]
[Authorize]
[RoleBasedAuth(UserRoles.Patient, UserRoles.Admin)]
public sealed class PortalController(
    IPortalService portalService,
    IAppointmentService appointmentService,
    IUserService userService) : AppController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var dashboard = CurrentUserId is { } userId
            ? await portalService.GetDashboardAsync(userId, cancellationToken)
            : null;

        if (dashboard is null)
        {
            ViewBag.NoLinkedPatient = true;
            return View(default(PortalDashboardResponse));
        }

        await TryLogSessionAsync(dashboard.Profile.PatientId, cancellationToken);
        return View(dashboard);
    }

    [HttpGet("appointments")]
    public async Task<IActionResult> Appointments(CancellationToken cancellationToken)
    {
        IReadOnlyList<PortalAppointmentResponse> appointments = CurrentUserId is { } userId
            ? await portalService.GetAppointmentsAsync(userId, cancellationToken)
            : [];
        return View(appointments);
    }

    [HttpGet("doctors")]
    public async Task<IActionResult> Doctors(CancellationToken cancellationToken)
    {
        var users = await userService.GetAllAsync(cancellationToken);
        var doctors = users
            .Where(u => u.Role == UserRoles.Doctor && u.IsActive)
            .Select(u => new { u.Id, Name = $"{u.FirstName} {u.LastName}".Trim().Length > 0 ? $"{u.FirstName} {u.LastName}".Trim() : u.Username })
            .ToList();
        return Json(doctors);
    }

    [HttpPost("book-appointment")]
    public async Task<IActionResult> BookAppointment([FromForm] BookPortalAppointmentRequest request, CancellationToken cancellationToken)
    {
        // Resolve the patient's own PatientId from the portal profile
        var profile = CurrentUserId is { } userId
            ? await portalService.GetProfileAsync(userId, cancellationToken)
            : null;

        if (profile is null)
        {
            TempData["Error"] = "Unable to retrieve your patient profile. Please try again.";
            return RedirectToAction(nameof(Appointments));
        }

        var apptRequest = new CreateAppointmentRequest(
            profile.PatientId,
            request.DoctorUserId,
            request.ScheduledAtUtc,
            request.DurationMinutes,
            request.Type,
            request.Reason);

        var result = await RunAsync(() => appointmentService.CreateAsync(apptRequest, cancellationToken),
            "Failed to book appointment. Please check the selected date and try again.");

        if (result.Ok)
            TempData["SuccessMessage"] = "Appointment requested successfully.";
        else
            TempData["Error"] = result.Error;

        return RedirectToAction(nameof(Appointments));
    }

    [HttpGet("prescriptions")]
    public async Task<IActionResult> Prescriptions(CancellationToken cancellationToken)
    {
        IReadOnlyList<PortalPrescriptionResponse> prescriptions = CurrentUserId is { } userId
            ? await portalService.GetPrescriptionsAsync(userId, cancellationToken)
            : [];
        return View(prescriptions);
    }

    [HttpGet("profile")]
    public async Task<IActionResult> Profile(CancellationToken cancellationToken)
    {
        var profile = CurrentUserId is { } userId
            ? await portalService.GetProfileAsync(userId, cancellationToken)
            : null;

        if (profile is null)
        {
            ViewBag.NoLinkedPatient = true;
            return View(default(PortalProfileResponse));
        }

        return View(profile);
    }

    [HttpPost("profile")]
    public async Task<IActionResult> Profile(UpdatePortalProfileRequest request, CancellationToken cancellationToken)
    {
        if (CurrentUserId is not { } userId)
            return RedirectToAction(nameof(Profile));

        var result = await RunAsync(() => portalService.UpdateProfileAsync(userId, request, cancellationToken), "Failed to update profile.");
        if (!result.Ok || result.Value is null)
        {
            ModelState.AddModelError(string.Empty, result.Error ?? "Failed to update profile.");
            var existing = await portalService.GetProfileAsync(userId, cancellationToken);
            return View(existing);
        }

        TempData["SuccessMessage"] = "Profile updated successfully.";
        return RedirectToAction(nameof(Profile));
    }

    private async Task TryLogSessionAsync(Guid patientId, CancellationToken cancellationToken)
    {
        try
        {
            await portalService.LogSessionAsync(new LogPortalSessionRequest(
                CurrentUserId ?? Guid.Empty,
                patientId,
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                Request.Headers.UserAgent.ToString()), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Session logging is non-critical; never throw
        }
    }
}
