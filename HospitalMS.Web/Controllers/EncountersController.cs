using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("encounters")]
[Authorize]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse)]
public sealed class EncountersController(
    IEncounterService encounterService,
    IPatientService patientService,
    IUserService userService) : AppController
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] Guid? patientId, [FromQuery] int? page, CancellationToken cancellationToken)
    {
        var encounters = await encounterService.GetPageAsync(patientId, null, null, new PageRequest(page), cancellationToken);

        if (patientId.HasValue)
        {
            ViewBag.Patient = await patientService.GetByIdAsync(patientId.Value, cancellationToken);
        }

        return View(encounters);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken cancellationToken)
    {
        var encounter = await encounterService.GetByIdAsync(id, cancellationToken);
        if (encounter is null) return NotFound();
        return View(encounter);
    }

    [HttpGet("create")]
    public async Task<IActionResult> Create([FromQuery] Guid? patientId, [FromQuery] Guid? appointmentId, CancellationToken cancellationToken)
    {
        await LoadFormListsAsync(cancellationToken);
        ViewBag.PreselectedPatientId = patientId;
        ViewBag.PreselectedAppointmentId = appointmentId;

        return View(new CreateEncounterRequest(
            patientId ?? Guid.Empty,
            Guid.Empty,
            "Outpatient",
            appointmentId));
    }

    [HttpPost("create")]
    public async Task<IActionResult> Create(CreateEncounterRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => encounterService.CreateAsync(request, cancellationToken), "Failed to create encounter.");
        if (!result.Ok)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadFormListsAsync(cancellationToken);
            return View(request);
        }

        return RedirectToAction("Detail", new { id = result.Value!.Id });
    }

    [HttpGet("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var encounter = await encounterService.GetByIdAsync(id, cancellationToken);
        if (encounter is null) return NotFound();

        ViewBag.Encounter = encounter;
        return View(new UpdateEncounterRequest(
            encounter.EncounterType,
            encounter.ChiefComplaint,
            encounter.HistoryOfPresentIllness,
            encounter.Examination,
            encounter.Assessment,
            encounter.Plan,
            encounter.FollowUpNotes));
    }

    [HttpPost("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, UpdateEncounterRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => encounterService.UpdateAsync(id, request, cancellationToken), "Failed to update encounter.");
        if (!result.Ok)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            ViewBag.Encounter = await encounterService.GetByIdAsync(id, cancellationToken);
            return View(request);
        }

        return RedirectToAction("Detail", new { id });
    }

    [HttpPost("{id:guid}/diagnoses")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> AddDiagnosis(Guid id, AddDiagnosisRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.IcdCode) || string.IsNullOrWhiteSpace(request.Description))
        {
            TempData["Error"] = "ICD code and description are both required.";
            return RedirectToAction("Detail", new { id });
        }

        var normalized = request with
        {
            IcdCode = request.IcdCode.Trim().ToUpperInvariant(),
            Description = request.Description.Trim()
        };
        await RunWithToastAsync(() => encounterService.AddDiagnosisAsync(id, normalized, cancellationToken),
            "Failed to add diagnosis.", "Diagnosis added.");

        return RedirectToAction("Detail", new { id });
    }

    [HttpPost("{id:guid}/diagnoses/{diagnosisId:guid}/delete")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> RemoveDiagnosis(Guid id, Guid diagnosisId, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => encounterService.DeleteDiagnosisAsync(id, diagnosisId, cancellationToken),
            "Failed to remove diagnosis.", "Diagnosis removed.");
        return RedirectToAction("Detail", new { id });
    }

    [HttpPost("{id:guid}/vitals")]
    public async Task<IActionResult> AddVitals(Guid id, [FromForm] AddVitalsRequest request, CancellationToken cancellationToken)
    {
        if (request is { HeightCm: null, WeightKg: null, TemperatureCelsius: null, BloodPressureSystolic: null,
                         BloodPressureDiastolic: null, HeartRateBpm: null, RespiratoryRate: null, OxygenSaturationPct: null })
        {
            TempData["Error"] = "Enter at least one measurement.";
            return RedirectToAction("Detail", new { id });
        }

        if (CurrentUserId is not { } userId)
        {
            TempData["Error"] = "Your session has no user id; sign in again.";
            return RedirectToAction("Detail", new { id });
        }

        await RunWithToastAsync(() => encounterService.AddVitalsAsync(id, userId, request, cancellationToken),
            "Failed to record vitals.", "Vitals recorded.");
        return RedirectToAction("Detail", new { id });
    }

    [HttpPost("{id:guid}/close")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Close(Guid id, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => encounterService.CloseAsync(id, cancellationToken), "Failed to close encounter.");
        return RedirectToAction("Detail", new { id });
    }

    private async Task LoadFormListsAsync(CancellationToken cancellationToken)
    {
        ViewBag.Patients = await patientService.GetAllAsync(cancellationToken);
        var users = await userService.GetAllAsync(cancellationToken);
        ViewBag.Doctors = users.Where(u => u.Role is "Doctor" or "Administrator").ToList();
    }
}
