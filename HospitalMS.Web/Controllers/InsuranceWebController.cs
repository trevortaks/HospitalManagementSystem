using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("insurance")]
[Authorize]
[RoleBasedAuth(UserRoles.Admin, UserRoles.AccountsManager)]
public sealed class InsuranceWebController(IInsuranceService insuranceService) : AppController
{
    [HttpGet("providers")]
    public async Task<IActionResult> Providers(CancellationToken cancellationToken)
    {
        var providers = await insuranceService.GetAllProvidersAsync(cancellationToken: cancellationToken);
        ViewData["Title"] = "Insurance Providers";
        ViewData["ActivePage"] = "Insurance";
        return View(ViewPath("Providers"), providers);
    }

    [HttpGet("providers/create")]
    [RoleBasedAuth(UserRoles.Admin)]
    public IActionResult CreateProvider()
    {
        ViewData["Title"] = "New Insurance Provider";
        ViewData["ActivePage"] = "Insurance";
        return View(ViewPath("CreateProvider"));
    }

    [HttpPost("providers/create")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> CreateProvider(CreateInsuranceProviderRequest request, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => insuranceService.CreateProviderAsync(request, cancellationToken), "Failed to create provider.");
        return RedirectToAction(nameof(Providers));
    }

    [HttpPost("providers/{id:guid}/toggle")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> ToggleProvider(Guid id, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => insuranceService.ToggleProviderActiveAsync(id, cancellationToken), "Failed to update provider.");
        return RedirectToAction(nameof(Providers));
    }

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> PatientCoverage(Guid patientId, CancellationToken cancellationToken)
    {
        var coverage = await insuranceService.GetPatientInsuranceAsync(patientId, cancellationToken);
        var providers = await insuranceService.GetAllProvidersAsync(true, cancellationToken);

        ViewBag.PatientId = patientId;
        ViewBag.Providers = providers;
        ViewData["Title"] = "Patient Coverage";
        ViewData["ActivePage"] = "Insurance";
        return View(ViewPath("PatientCoverage"), coverage);
    }

    [HttpPost("patient/add")]
    public async Task<IActionResult> AddPatientInsurance(AddPatientInsuranceRequest request, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => insuranceService.AddPatientInsuranceAsync(request, cancellationToken), "Failed to add policy.");
        return RedirectToAction(nameof(PatientCoverage), new { patientId = request.PatientId });
    }

    [HttpPost("patient/{id:guid}/set-primary")]
    public async Task<IActionResult> SetPrimary(Guid id, [FromForm] Guid patientId, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => insuranceService.SetPrimaryAsync(id, cancellationToken), "Failed to set the primary policy.");
        return RedirectToAction(nameof(PatientCoverage), new { patientId });
    }

    [HttpPost("patient/{id:guid}/delete")]
    public async Task<IActionResult> DeletePatientInsurance(Guid id, [FromForm] Guid patientId, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => insuranceService.DeletePatientInsuranceAsync(id, cancellationToken), "Failed to remove policy.");
        return RedirectToAction(nameof(PatientCoverage), new { patientId });
    }

    // The views live in Views/Insurance, not in the folder named after this controller.
    private static string ViewPath(string view) => $"~/Views/Insurance/{view}.cshtml";
}
