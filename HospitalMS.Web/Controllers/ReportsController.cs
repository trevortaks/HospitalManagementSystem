using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("reports")]
[Authorize]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.AccountsManager)]
public sealed class ReportsController(IAnalyticsService analyticsService) : AppController
{
    [HttpGet("")]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        var summary = await analyticsService.GetDashboardSummaryAsync(ct);
        ViewData["Title"]      = "Dashboard";
        ViewData["ActivePage"] = "Reports";
        return View(summary);
    }

    [HttpGet("patients")]
    public async Task<IActionResult> Patients(CancellationToken ct)
    {
        var report = await analyticsService.GetPatientDemographicsAsync(ct);
        ViewData["Title"]      = "Patient Demographics";
        ViewData["ActivePage"] = "Reports";
        return View(report);
    }

    [HttpGet("revenue")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.AccountsManager)]
    public async Task<IActionResult> Revenue(CancellationToken ct)
    {
        var report = await analyticsService.GetRevenueReportAsync(ct);
        ViewData["Title"]      = "Revenue Report";
        ViewData["ActivePage"] = "Reports";
        return View(report);
    }

    [HttpGet("occupancy")]
    public async Task<IActionResult> Occupancy(CancellationToken ct)
    {
        var report = await analyticsService.GetBedOccupancyReportAsync(ct);
        ViewData["Title"]      = "Bed Occupancy";
        ViewData["ActivePage"] = "Reports";
        return View(report);
    }

    [HttpGet("inventory")]
    public async Task<IActionResult> Inventory(CancellationToken ct)
    {
        var report = await analyticsService.GetInventoryStatusReportAsync(ct);
        ViewData["Title"]      = "Inventory Status";
        ViewData["ActivePage"] = "Reports";
        return View(report);
    }
}
