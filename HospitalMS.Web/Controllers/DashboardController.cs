using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("dashboard")]
[RequireSession]
public sealed class DashboardController(IHttpClientFactory f) : AppController(f)
{

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var role   = HttpContext.Session.GetString("role") ?? string.Empty;
        var userId = HttpContext.Session.GetString("userId") ?? string.Empty;

        ViewData["Title"]      = "Dashboard";
        ViewData["ActivePage"] = "Dashboard";

        return role switch
        {
            UserRoles.Doctor  => await DoctorDashboard(userId, cancellationToken),
            UserRoles.Nurse   => RedirectToAction("Triage", "Visits"), // their day is the triage queue
            UserRoles.Patient => await PatientDashboard(cancellationToken),
            _                 => await AdminDashboard(cancellationToken)
        };
    }

    // ── Admin / HR Manager / default ────────────────────────────────────────

    private async Task<IActionResult> AdminDashboard(CancellationToken ct)
    {
        var client = Api();

        var patientsTask = GetIfAllowedAsync<PagedResult<PatientResponse>>(client, "/api/patients/page?sort=registered&desc=true&pageSize=6", ct);
        var usersTask    = GetIfAllowedAsync<IReadOnlyList<UserSummary>>(client, "/api/users", ct);
        var summaryTask  = GetIfAllowedAsync<DashboardSummary>(client, "/api/analytics/dashboard", ct);
        var hrTask       = GetIfAllowedAsync<HRSummary>(client, "/api/hr/summary", ct);
        var staffTask    = GetStaffAsync(client, ct);

        await Task.WhenAll(patientsTask, usersTask, summaryTask, hrTask, staffTask);

        var patients = await patientsTask;
        var users    = await usersTask    ?? [];
        var staff    = await staffTask;

        var vm = new DashboardViewModel
        {
            TotalPatients  = patients?.Total ?? 0,
            TotalDoctors   = staff.Count(u => u.Role == UserRoles.Doctor),
            TotalNurses    = staff.Count(u => u.Role == UserRoles.Nurse),
            TotalStaff     = users.Count,
            RecentPatients = patients?.Items ?? [],
            RecentStaff    = [.. users.Take(8)],
            Summary        = await summaryTask,
            HRSummary      = await hrTask
        };

        return View("AdminIndex", vm);
    }

    // ── Doctor ──────────────────────────────────────────────────────────────

    private async Task<IActionResult> DoctorDashboard(string userId, CancellationToken ct)
    {
        if (!Guid.TryParse(userId, out var doctorId))
            return await AdminDashboard(ct);

        var client = Api();

        var staffTask      = GetStaffAsync(client, ct, UserRoles.Doctor);
        var boardTask      = client.GetFromJsonAsync<VisitBoard>($"/api/visits?doctorUserId={doctorId}", ct);
        var encountersTask = client.GetFromJsonAsync<IReadOnlyList<EncounterResponse>>($"/api/encounters?attendingDoctorId={doctorId}&isClosed=false", ct);

        await Task.WhenAll(staffTask, boardTask, encountersTask);

        var encounters = await encountersTask ?? [];

        var allEncounters = await client.GetFromJsonAsync<IReadOnlyList<EncounterResponse>>(
            $"/api/encounters?attendingDoctorId={doctorId}", ct) ?? [];

        var vm = new DoctorDashboardViewModel
        {
            Doctor            = (await staffTask).FirstOrDefault(s => s.Id == doctorId)
                                ?? new StaffMember(doctorId, HttpContext.Session.GetString("username") ?? "Doctor", UserRoles.Doctor),
            Today             = (await boardTask)!,
            OpenEncounters    = encounters,
            TotalPatientsSeen = allEncounters.Select(e => e.PatientId).Distinct().Count()
        };

        return View("DoctorIndex", vm);
    }

    // ── Patient ─────────────────────────────────────────────────────────────

    private async Task<IActionResult> PatientDashboard(CancellationToken ct)
    {
        var client   = Api();
        var dashboard = await GetLinkedAsync<PortalDashboardResponse>(client, "/api/portal/dashboard", ct);
        if (dashboard is null) return RedirectToAction("Link", "Portal");

        var next = dashboard.UpcomingAppointments
            .Where(a => a.ScheduledAtUtc >= DateTime.UtcNow
                     && a.Status != "Cancelled" && a.Status != "NoShow")
            .OrderBy(a => a.ScheduledAtUtc)
            .FirstOrDefault();

        await TryLogPortalSessionAsync(client, ct);

        return View("PatientIndex", new PatientDashboardViewModel
        {
            Dashboard       = dashboard,
            NextAppointment = next
        });
    }

    private async Task TryLogPortalSessionAsync(HttpClient client, CancellationToken ct)
    {
        try
        {
            await client.PostAsJsonAsync("/api/portal/session",
                new LogPortalSessionRequest(
                HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString()), ct);
        }
        catch { }
    }
}
