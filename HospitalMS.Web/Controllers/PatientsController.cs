using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("patients")]
[RequireSession]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Receptionist)]
public sealed class PatientsController(
    IPatientService patientService,
    IAppointmentService appointmentService,
    IEncounterService encounterService,
    IPrescriptionService prescriptionService,
    ILabService labService,
    IImagingService imagingService,
    IBillingService billingService) : AppController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var patients = await patientService.GetAllAsync(cancellationToken);
        return View(patients);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        var patient = await patientService.GetByIdAsync(id, cancellationToken);
        if (patient is null) return NotFound();

        // Each section is shown only to the roles allowed to read that kind of record.
        ViewData["ActivePage"] = "Patients";
        return View(new PatientDetailViewModel
        {
            Patient = patient,
            Appointments = await appointmentService.GetAllAsync(patientId: id, cancellationToken: cancellationToken),
            Encounters = InAnyRole(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse)
                ? await encounterService.GetAllAsync(patientId: id, cancellationToken: cancellationToken) : [],
            Prescriptions = InAnyRole(UserRoles.Admin, UserRoles.Doctor, UserRoles.Pharmacist)
                ? await prescriptionService.GetAllAsync(patientId: id, cancellationToken: cancellationToken) : [],
            LabOrders = InAnyRole(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.LabTechnician)
                ? await labService.GetAllOrdersAsync(patientId: id, cancellationToken: cancellationToken) : [],
            ImagingRequests = InAnyRole(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Radiologist)
                ? await imagingService.GetAllRequestsAsync(patientId: id, cancellationToken: cancellationToken) : [],
            Invoices = InAnyRole(UserRoles.Admin, UserRoles.AccountsManager, UserRoles.Doctor, UserRoles.Receptionist)
                ? await billingService.GetAllInvoicesAsync(patientId: id, cancellationToken: cancellationToken) : []
        });
    }

    [HttpGet("create")]
    public IActionResult Create() => View(new CreatePatientRequest(string.Empty, string.Empty, string.Empty, DateTime.Today, string.Empty));

    [HttpPost("create")]
    public async Task<IActionResult> Create(CreatePatientRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => patientService.CreateAsync(request, cancellationToken), "Failed to create patient.");
        if (!result.Ok)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(request);
        }

        TempData["SuccessMessage"] = "Patient record created.";
        return RedirectToAction("Index");
    }

    [HttpGet("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var patient = await patientService.GetByIdAsync(id, cancellationToken);
        if (patient is null)
            return NotFound();

        return View(new UpdatePatientRequest(
            patient.FirstName, patient.LastName, patient.DateOfBirth, patient.Email,
            patient.PhoneNumber, patient.Gender, patient.BloodGroup,
            patient.AddressLine1, patient.AddressLine2, patient.City, patient.State,
            patient.PostalCode, patient.Country,
            patient.EmergencyContactName, patient.EmergencyContactPhone,
            patient.EmergencyContactRelationship, patient.EmergencyContactEmail,
            patient.Allergies, patient.ChronicConditions, patient.Notes));
    }

    [HttpPost("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, UpdatePatientRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => patientService.UpdateAsync(id, request, cancellationToken), "Failed to update patient.");
        if (!result.Ok)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(request);
        }

        TempData["SuccessMessage"] = "Patient record updated.";
        return RedirectToAction("Index");
    }

    [HttpPost("{id:guid}/delete")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => patientService.DeleteAsync(id, cancellationToken),
            "Failed to delete patient.", "Patient record deleted.");
        return RedirectToAction("Index");
    }
}
