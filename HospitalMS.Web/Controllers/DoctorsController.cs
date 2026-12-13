using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("doctors")]
[Authorize]
[RoleBasedAuth(UserRoles.Admin)]
public sealed class DoctorsController(
    IUserService userService,
    IAppointmentService appointmentService,
    IEncounterService encounterService,
    IHRService hrService) : AppController
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var allUsers = await userService.GetAllAsync(ct);
        var doctors  = allUsers.Where(u => u.Role == UserRoles.Doctor).ToList();

        ViewData["Title"]      = "Doctors";
        ViewData["ActivePage"] = "Doctors";
        return View(doctors);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        var staff = await userService.GetByIdAsync(id, ct);
        if (staff is null) return NotFound();

        var employeeRecord = (await hrService.GetEmployeesAsync(userId: id, ct: ct)).FirstOrDefault();
        IReadOnlyList<LeaveRequestResponse> leaveRequests = employeeRecord is null
            ? []
            : await hrService.GetLeaveRequestsAsync(employeeRecordId: employeeRecord.Id, ct: ct);

        ViewData["ActivePage"] = "Doctors";
        return View(new StaffDetailViewModel
        {
            Staff          = staff,
            EmployeeRecord = employeeRecord,
            Appointments   = await appointmentService.GetAllAsync(doctorUserId: id, cancellationToken: ct),
            Encounters     = await encounterService.GetAllAsync(attendingDoctorId: id, cancellationToken: ct),
            LeaveRequests  = leaveRequests
        });
    }

    [HttpPost("create")]
    public async Task<IActionResult> Create([FromForm] RegisterRequest request, CancellationToken ct)
    {
        ModelState.Remove(nameof(RegisterRequest.Role)); // set here, not by the form
        var result = await RunAsync(() => userService.RegisterAsync(request with { Role = UserRoles.Doctor }, ct),
            "Failed to create doctor account. Username may already be taken.");

        if (result.Ok)
            TempData["SuccessMessage"] = "Doctor account created successfully.";
        else
            TempData["Error"] = result.Error;

        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct)
    {
        var doctor = await userService.GetByIdAsync(id, ct);
        if (doctor is null) return NotFound();

        ViewData["ActivePage"] = "Doctors";
        ViewData["DoctorId"] = id;
        ViewData["DoctorName"] = $"{doctor.FirstName} {doctor.LastName}".Trim().Length > 0
            ? $"{doctor.FirstName} {doctor.LastName}".Trim()
            : doctor.Username;

        return View(new UpdateUserProfileRequest(
            doctor.FirstName, doctor.LastName, doctor.PhoneNumber,
            doctor.AddressLine1, doctor.City, doctor.PostalCode, doctor.Country,
            doctor.Specialization, doctor.LicenseNumber, doctor.Bio));
    }

    [HttpPost("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, [FromForm] UpdateUserProfileRequest request, CancellationToken ct)
    {
        await RunWithToastAsync(() => userService.UpdateProfileAsync(id, request, ct),
            "Failed to update doctor profile.", "Doctor profile updated.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:guid}/toggle")]
    public async Task<IActionResult> Toggle(Guid id, CancellationToken ct)
    {
        await RunWithToastAsync(() => userService.ToggleActiveAsync(id, ct),
            "Failed to update doctor status.", "Doctor status updated.");
        return RedirectToAction(nameof(Index));
    }
}
