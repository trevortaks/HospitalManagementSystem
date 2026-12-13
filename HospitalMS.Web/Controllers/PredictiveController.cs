using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("predictive")]
[Authorize]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
public sealed class PredictiveController(IPredictiveAnalyticsService predictiveService) : AppController
{
    [HttpGet("")]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        var summary = await predictiveService.GetInsightsSummaryAsync(ct);
        ViewData["Title"]      = "Predictive Insights";
        ViewData["ActivePage"] = "Predictive";
        return View(summary);
    }

    [HttpGet("readmission")]
    public async Task<IActionResult> Readmission(CancellationToken ct)
    {
        var risks = await predictiveService.GetReadmissionRisksAsync(50, ct);
        ViewData["Title"]      = "Readmission Risk";
        ViewData["ActivePage"] = "Predictive";
        return View(risks.ToList());
    }

    [HttpGet("stock")]
    public async Task<IActionResult> Stock(CancellationToken ct)
    {
        var predictions = await predictiveService.GetLowStockPredictionsAsync(ct);
        ViewData["Title"]      = "Stock Predictions";
        ViewData["ActivePage"] = "Predictive";
        return View(predictions.ToList());
    }
}
