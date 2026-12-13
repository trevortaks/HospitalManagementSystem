using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence.Entities;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("dashboard")]
[Authorize]
public sealed class DashboardController(
    IPatientService patientService,
    IUserService userService,
    IAnalyticsService analyticsService,
    IHRService hrService,
    IAppointmentService appointmentService,
    IEncounterService encounterService,
    IPortalService portalService) : AppController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"]      = "Dashboard";
        ViewData["ActivePage"] = "Dashboard";

        if (User.IsInRole(UserRoles.Doctor))  return await DoctorDashboard(cancellationToken);
        if (User.IsInRole(UserRoles.Nurse))   return await NurseDashboard(cancellationToken);
        if (User.IsInRole(UserRoles.Patient)) return await PatientDashboard(cancellationToken);
        return await AdminDashboard(cancellationToken);
    }

    // ── Admin / HR Manager / default ────────────────────────────────────────

    private async Task<IActionResult> AdminDashboard(CancellationToken ct)
    {
        // Each panel is filled only for the roles allowed to read it; the rest stay empty.
        IReadOnlyList<PatientResponse> patients =
            InAnyRole(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist)
                ? await patientService.GetAllAsync(ct) : [];
        IReadOnlyList<UserSummary> staff =
            InAnyRole(UserRoles.Admin) ? await userService.GetAllAsync(ct) : [];
        var summary = InAnyRole(UserRoles.Admin, UserRoles.Doctor, UserRoles.AccountsManager)
            ? await analyticsService.GetDashboardSummaryAsync(ct) : null;
        var hrSummary = InAnyRole(UserRoles.Admin, UserRoles.HRManager)
            ? await hrService.GetSummaryAsync(ct) : null;

        var vm = new DashboardViewModel
        {
            TotalPatients  = patients.Count,
            TotalDoctors   = staff.Count(u => u.Role == UserRoles.Doctor),
            TotalNurses    = staff.Count(u => u.Role == UserRoles.Nurse),
            TotalStaff     = staff.Count,
            RecentPatients = [.. patients.OrderByDescending(p => p.CreatedAtUtc).Take(6)],
            RecentStaff    = [.. staff.Take(8)],
            Summary        = summary,
            HRSummary      = hrSummary
        };

        return View("AdminIndex", vm);
    }

    // ── Doctor ──────────────────────────────────────────────────────────────

    private async Task<IActionResult> DoctorDashboard(CancellationToken ct)
    {
        if (CurrentUserId is not { } doctorId)
            return await AdminDashboard(ct);

        var today = DateTime.UtcNow.Date;

        var doctor        = await userService.GetByIdAsync(doctorId, ct);
        var allAppts      = await appointmentService.GetAllAsync(doctorUserId: doctorId, cancellationToken: ct);
        var allEncounters = await encounterService.GetAllAsync(attendingDoctorId: doctorId, cancellationToken: ct);

        var todayAppts = allAppts
            .Where(a => a.ScheduledAtUtc.Date == today
                     && a.Status != AppointmentStatus.Cancelled
                     && a.Status != AppointmentStatus.NoShow)
            .OrderBy(a => a.ScheduledAtUtc)
            .ToList();

        var completedToday = allAppts.Count(a =>
            a.ScheduledAtUtc.Date == today && a.Status == AppointmentStatus.Completed);

        var vm = new DoctorDashboardViewModel
        {
            Doctor            = doctor ?? new UserSummary(doctorId, User.Identity?.Name ?? string.Empty, string.Empty, UserRoles.Doctor, true, DateTime.UtcNow),
            TodayAppointments = todayAppts,
            OpenEncounters    = [.. allEncounters.Where(e => !e.IsClosed)],
            TotalPatientsSeen = allEncounters.Select(e => e.PatientId).Distinct().Count(),
            CompletedToday    = completedToday
        };

        return View("DoctorIndex", vm);
    }

    // ── Patient ─────────────────────────────────────────────────────────────

    private async Task<IActionResult> PatientDashboard(CancellationToken ct)
    {
        var dashboard = CurrentUserId is { } userId
            ? await portalService.GetDashboardAsync(userId, ct)
            : null;

        if (dashboard is null)
        {
            ViewData["NoLinkedPatient"] = true;
            return View("PatientIndex", (PatientDashboardViewModel?)null);
        }

        var next = dashboard.UpcomingAppointments
            .Where(a => a.ScheduledAtUtc >= DateTime.UtcNow
                     && a.Status != "Cancelled" && a.Status != "NoShow")
            .OrderBy(a => a.ScheduledAtUtc)
            .FirstOrDefault();

        await TryLogPortalSessionAsync(dashboard.Profile.PatientId, ct);

        return View("PatientIndex", new PatientDashboardViewModel
        {
            Dashboard       = dashboard,
            NextAppointment = next
        });
    }

    private async Task TryLogPortalSessionAsync(Guid patientId, CancellationToken ct)
    {
        try
        {
            await portalService.LogSessionAsync(
                new LogPortalSessionRequest(CurrentUserId ?? Guid.Empty, patientId, null, null), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Session logging is non-critical; never fail the page for it.
        }
    }

    // ── Nurse ────────────────────────────────────────────────────────────────

    private async Task<IActionResult> NurseDashboard(CancellationToken ct)
    {
        var today = DateTime.UtcNow.Date;

        var appointments = await appointmentService.GetAllAsync(cancellationToken: ct);

        var queue = appointments
            .Where(a => a.ScheduledAtUtc.Date == today
                     && a.Status != AppointmentStatus.Cancelled
                     && a.Status != AppointmentStatus.NoShow
                     && a.Status != AppointmentStatus.Completed)
            .OrderBy(a => a.ScheduledAtUtc)
            .ToList();

        var vitalsRecorded = appointments.Count(a =>
            a.ScheduledAtUtc.Date == today && a.PreConsultVitals is not null);

        var vm = new NurseDashboardViewModel
        {
            TriageQueue         = queue,
            VitalsRecordedToday = vitalsRecorded,
            PendingTriage       = queue.Count(a => a.PreConsultVitals is null)
        };

        return View("NurseIndex", vm);
    }
}
