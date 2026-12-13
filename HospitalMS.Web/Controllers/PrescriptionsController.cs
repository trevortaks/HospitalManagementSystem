using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("prescriptions")]
[Authorize]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Pharmacist)]
public sealed class PrescriptionsController(
    IPrescriptionService prescriptionService,
    IMedicationService medicationService,
    IPatientService patientService,
    IUserService userService) : AppController
{
    [HttpGet]
    public async Task<IActionResult> Index(
        [FromQuery] Guid? patientId,
        [FromQuery] Guid? encounterId,
        [FromQuery] int? page, CancellationToken cancellationToken)
    {
        var prescriptions = await prescriptionService.GetPageAsync(patientId, encounterId, null, new PageRequest(page), cancellationToken);

        if (patientId.HasValue && InAnyRole(UserRoles.Admin, UserRoles.Doctor))
        {
            ViewBag.Patient = await patientService.GetByIdAsync(patientId.Value, cancellationToken);
        }

        ViewBag.PatientId = patientId;
        ViewBag.EncounterId = encounterId;
        return View(prescriptions);
    }

    [HttpGet("queue")]
    public async Task<IActionResult> Queue(CancellationToken cancellationToken)
    {
        var prescriptions = await prescriptionService.GetAllAsync(status: "Active", cancellationToken: cancellationToken);
        return View(prescriptions);
    }

    [HttpGet("create")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Create(
        [FromQuery] Guid? encounterId,
        [FromQuery] Guid? patientId,
        CancellationToken cancellationToken)
    {
        await LoadFormListsAsync(cancellationToken);
        ViewBag.PreselectedEncounterId = encounterId;
        ViewBag.PreselectedPatientId = patientId;

        return View(new CreatePrescriptionRequest(
            encounterId ?? Guid.Empty,
            patientId ?? Guid.Empty,
            Guid.Empty, Guid.Empty,
            string.Empty, string.Empty));
    }

    [HttpPost("create")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Create(CreatePrescriptionRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => prescriptionService.CreateAsync(request, cancellationToken), "Failed to create prescription.");
        if (!result.Ok)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadFormListsAsync(cancellationToken);
            return View(request);
        }

        TempData["SuccessMessage"] = "Prescription created.";
        return RedirectToAction(nameof(Index), new { patientId = request.PatientId });
    }

    [HttpPost("{id:guid}/dispense")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> Dispense(Guid id, [FromForm] int QuantityDispensed, [FromForm] Guid DispensedByUserId, CancellationToken cancellationToken)
    {
        var request = new DispensePrescriptionRequest(QuantityDispensed, DispensedByUserId);
        await RunWithToastAsync(() => prescriptionService.DispenseAsync(id, request, cancellationToken),
            "Failed to dispense prescription.", "Prescription dispensed.");
        return RedirectToAction(nameof(Queue));
    }

    [HttpPost("{id:guid}/cancel")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Cancel(Guid id, Guid? patientId, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => prescriptionService.CancelAsync(id, cancellationToken), "Failed to cancel prescription.");
        return RedirectToAction(nameof(Index), new { patientId });
    }

    private async Task LoadFormListsAsync(CancellationToken cancellationToken)
    {
        ViewBag.Medications = await medicationService.GetAllAsync(true, cancellationToken);
        var users = await userService.GetAllAsync(cancellationToken);
        ViewBag.Doctors = users.Where(u => u.Role is "Doctor" or "Administrator").ToList();
    }
}
