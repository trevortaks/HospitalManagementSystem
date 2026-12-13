using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("beds")]
[Authorize]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Nurse, UserRoles.Doctor, UserRoles.Receptionist)]
public sealed class BedManagementController(IBedManagementService bedService, IUserService userService) : AppController
{
    // ── Wards ─────────────────────────────────────────────────────────────────

    [HttpGet("wards")]
    public async Task<IActionResult> Wards(CancellationToken cancellationToken)
    {
        var wards = await bedService.GetAllWardsAsync(cancellationToken: cancellationToken);
        ViewData["Title"] = "Wards";
        ViewData["ActivePage"] = "Beds";
        return View(ViewPath("Wards"), wards);
    }

    [HttpGet("wards/create")]
    [RoleBasedAuth(UserRoles.Admin)]
    public IActionResult CreateWard()
    {
        ViewData["Title"] = "Create Ward";
        ViewData["ActivePage"] = "Beds";
        return View(ViewPath("CreateWard"));
    }

    [HttpPost("wards/create")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> CreateWard(CreateWardRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => bedService.CreateWardAsync(request, cancellationToken), "Failed to create ward.");
        if (result.Ok) return RedirectToAction(nameof(Wards));

        ViewData["Error"] = result.Error;
        ViewData["Title"] = "Create Ward";
        ViewData["ActivePage"] = "Beds";
        return View(ViewPath("CreateWard"), request);
    }

    [HttpPost("wards/{id:guid}/toggle")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> ToggleWard(Guid id, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => bedService.ToggleWardActiveAsync(id, cancellationToken), "Failed to update ward.");
        return RedirectToAction(nameof(Wards));
    }

    // ── Beds ─────────────────────────────────────────────────────────────────

    [HttpGet("wards/{wardId:guid}")]
    public async Task<IActionResult> WardDetail(Guid wardId, CancellationToken cancellationToken)
    {
        var ward = await bedService.GetWardByIdAsync(wardId, cancellationToken);
        if (ward is null) return NotFound();

        var beds = await bedService.GetBedsByWardAsync(wardId, cancellationToken);

        ViewBag.Ward = ward;
        ViewBag.Allocations = await bedService.GetActiveAllocationsAsync(wardId, cancellationToken);
        ViewData["Title"] = $"{ward.Name} — Beds";
        ViewData["ActivePage"] = "Beds";
        return View(ViewPath("WardDetail"), beds);
    }

    [HttpGet("wards/{wardId:guid}/beds/create")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> CreateBed(Guid wardId, CancellationToken cancellationToken)
    {
        var ward = await bedService.GetWardByIdAsync(wardId, cancellationToken);
        if (ward is null) return NotFound();

        ViewBag.Ward = ward;
        ViewData["Title"] = "Add Bed";
        ViewData["ActivePage"] = "Beds";
        return View(ViewPath("CreateBed"), new CreateBedRequest(wardId, string.Empty));
    }

    [HttpPost("wards/{wardId:guid}/beds/create")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> CreateBed(Guid wardId, CreateBedRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => bedService.CreateBedAsync(request with { WardId = wardId }, cancellationToken), "Failed to add bed.");
        if (result.Ok) return RedirectToAction(nameof(WardDetail), new { wardId });

        ViewBag.Ward = await bedService.GetWardByIdAsync(wardId, cancellationToken);
        ViewData["Error"] = result.Error;
        ViewData["Title"] = "Add Bed";
        ViewData["ActivePage"] = "Beds";
        return View(ViewPath("CreateBed"), request);
    }

    [HttpPost("beds/{id:guid}/toggle")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> ToggleBed(Guid id, Guid wardId, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => bedService.ToggleBedActiveAsync(id, cancellationToken), "Failed to update bed.");
        return RedirectToAction(nameof(WardDetail), new { wardId });
    }

    // ── Allocations ───────────────────────────────────────────────────────────

    [HttpGet("allocate/{bedId:guid}")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Nurse, UserRoles.Doctor)]
    public async Task<IActionResult> Allocate(Guid bedId, CancellationToken cancellationToken)
    {
        var bed = await bedService.GetBedByIdAsync(bedId, cancellationToken);
        if (bed is null) return NotFound();

        await LoadAllocateFormAsync(bed, cancellationToken);
        return View(ViewPath("Allocate"));
    }

    [HttpPost("allocate/{bedId:guid}")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Nurse, UserRoles.Doctor)]
    public async Task<IActionResult> Allocate(Guid bedId, AllocateBedRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => bedService.AllocateBedAsync(request with { BedId = bedId }, cancellationToken), "Failed to allocate bed.");
        var bed = await bedService.GetBedByIdAsync(bedId, cancellationToken);

        if (result.Ok)
        {
            TempData["SuccessMessage"] = "Bed allocated.";
            return bed is null ? RedirectToAction(nameof(Wards)) : RedirectToAction(nameof(WardDetail), new { wardId = bed.WardId });
        }

        if (bed is null) return NotFound();
        await LoadAllocateFormAsync(bed, cancellationToken);
        ViewData["Error"] = result.Error;
        return View(ViewPath("Allocate"));
    }

    [HttpPost("discharge/{allocationId:guid}")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Nurse, UserRoles.Doctor)]
    public async Task<IActionResult> Discharge(Guid allocationId, DischargePatientRequest request, CancellationToken cancellationToken)
    {
        // The signed-in user is the one discharging, whatever the form posted.
        var dischargedBy = CurrentUserId ?? request.DischargedByUserId;
        await RunWithToastAsync(
            () => bedService.DischargePatientAsync(request with { AllocationId = allocationId, DischargedByUserId = dischargedBy }, cancellationToken),
            "Failed to discharge patient.", "Patient discharged.");
        return RedirectToAction(nameof(Wards));
    }

    private async Task LoadAllocateFormAsync(BedResponse bed, CancellationToken cancellationToken)
    {
        ViewBag.Bed = bed;
        ViewBag.Staff = await userService.GetAllAsync(cancellationToken);
        ViewData["Title"] = "Allocate Bed";
        ViewData["ActivePage"] = "Beds";
    }

    // The views live in Views/Beds, not in the folder named after this controller.
    private static string ViewPath(string view) => $"~/Views/Beds/{view}.cshtml";
}
