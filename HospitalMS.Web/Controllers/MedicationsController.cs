using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("medications")]
[Authorize]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Pharmacist)]
public sealed class MedicationsController(IMedicationService medicationService) : AppController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var meds = await medicationService.GetAllAsync(cancellationToken: cancellationToken);
        return View(meds);
    }

    [HttpGet("create")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public IActionResult Create() =>
        View(new CreateMedicationRequest(string.Empty, string.Empty));

    [HttpPost("create")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Create(CreateMedicationRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => medicationService.CreateAsync(request, cancellationToken), "Failed to create medication.");
        if (!result.Ok)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(request);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:guid}/edit")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var med = await medicationService.GetByIdAsync(id, cancellationToken);
        if (med is null) return NotFound();

        ViewBag.MedicationId = id;
        return View(new UpdateMedicationRequest(
            med.GenericName, med.Form, med.BrandName, med.Strength,
            med.RouteOfAdministration, med.IsControlled, med.IsActive));
    }

    [HttpPost("{id:guid}/edit")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Edit(Guid id, UpdateMedicationRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => medicationService.UpdateAsync(id, request, cancellationToken), "Failed to update medication.");
        if (!result.Ok)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            ViewBag.MedicationId = id;
            return View(request);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:guid}/toggle-active")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> ToggleActive(Guid id, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => medicationService.ToggleActiveAsync(id, cancellationToken), "Failed to update medication.");
        return RedirectToAction(nameof(Index));
    }
}
