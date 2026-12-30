using HospitalMS.Business.Models;
using HospitalMS.Common.Time;
using HospitalMS.Web.Documents;
using HospitalMS.Web.Filters;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("reports")]
[RequireSession]
public sealed class ReportsController(IHttpClientFactory f, HospitalClock clock) : AppController(f)
{

    [HttpGet("")]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        var client = Api();
        var summary = await client.GetFromJsonAsync<DashboardSummary>("/api/analytics/dashboard", ct);

        ViewData["Title"]      = "Dashboard";
        ViewData["ActivePage"] = "Reports";
        return View(summary);
    }

    [HttpGet("patients")]
    public async Task<IActionResult> Patients(CancellationToken ct)
    {
        var client = Api();
        var report = await client.GetFromJsonAsync<PatientDemographicsReport>("/api/analytics/patients", ct);

        ViewData["Title"]      = "Patient Demographics";
        ViewData["ActivePage"] = "Reports";
        return View(report);
    }

    [HttpGet("revenue")]
    public async Task<IActionResult> Revenue(CancellationToken ct)
    {
        var client = Api();
        var report = await client.GetFromJsonAsync<RevenueReport>("/api/analytics/revenue", ct);

        ViewData["Title"]      = "Revenue Report";
        ViewData["ActivePage"] = "Reports";
        return View(report);
    }

    [HttpGet("occupancy")]
    public async Task<IActionResult> Occupancy(CancellationToken ct)
    {
        var client = Api();
        var report = await client.GetFromJsonAsync<BedOccupancyReport>("/api/analytics/bed-occupancy", ct);

        ViewData["Title"]      = "Bed Occupancy";
        ViewData["ActivePage"] = "Reports";
        return View(report);
    }

    [HttpGet("inventory")]
    public async Task<IActionResult> Inventory(CancellationToken ct)
    {
        var client = Api();
        var report = await client.GetFromJsonAsync<InventoryStatusReport>("/api/analytics/inventory", ct);

        ViewData["Title"]      = "Inventory Status";
        ViewData["ActivePage"] = "Reports";
        return View(report);
    }

    // ── The same as documents ────────────────────────────────────────────────

    /// <summary>One document with the most important of all reports. Money by month is only for those who may see it.</summary>
    [HttpGet("pdf")]
    public async Task<IActionResult> OverviewPdf(CancellationToken ct)
    {
        var client = Api();
        var summary = (await client.GetFromJsonAsync<DashboardSummary>("/api/analytics/dashboard", ct))!;
        var beds = (await client.GetFromJsonAsync<BedOccupancyReport>("/api/analytics/bed-occupancy", ct))!;
        var stock = (await client.GetFromJsonAsync<InventoryStatusReport>("/api/analytics/inventory", ct))!;
        var revenue = await GetIfAllowedAsync<RevenueReport>(client, "/api/analytics/revenue", ct);
        return await PdfAsync(Name("hospital-overview"), x => AnalyticsDocuments.Overview(x, summary, beds, stock, revenue), ct);
    }

    [HttpGet("patients/pdf")]
    public Task<IActionResult> PatientsPdf(CancellationToken ct) => ReportPdfAsync<PatientDemographicsReport>("patients", "patient-demographics", AnalyticsDocuments.Patients, ct);

    [HttpGet("revenue/pdf")]
    public Task<IActionResult> RevenuePdf(CancellationToken ct) => ReportPdfAsync<RevenueReport>("revenue", "collections-overview", AnalyticsDocuments.Revenue, ct);

    [HttpGet("occupancy/pdf")]
    public Task<IActionResult> OccupancyPdf(CancellationToken ct) => ReportPdfAsync<BedOccupancyReport>("bed-occupancy", "bed-occupancy", AnalyticsDocuments.Occupancy, ct);

    [HttpGet("inventory/pdf")]
    public Task<IActionResult> InventoryPdf(CancellationToken ct) => ReportPdfAsync<InventoryStatusReport>("inventory", "inventory-status", AnalyticsDocuments.Inventory, ct);

    private async Task<IActionResult> ReportPdfAsync<T>(string source, string name, Func<DocumentContext, T, Report> make, CancellationToken ct) where T : class
    {
        var report = (await Api().GetFromJsonAsync<T>($"/api/analytics/{source}", ct))!;
        return await PdfAsync(Name(name), x => make(x, report), ct);
    }

    private string Name(string report) => $"{report}-{clock.Today:yyyy-MM-dd}";
}
