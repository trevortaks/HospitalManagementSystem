using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("nurses")]
[Authorize]
[RoleBasedAuth(UserRoles.Admin)]
public sealed class NursesController(
    IUserService userService,
    IEncounterService encounterService,
    IHRService hrService) : AppController
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var allUsers = await userService.GetAllAsync(ct);
        var nurses   = allUsers.Where(u => u.Role == UserRoles.Nurse).ToList();

        ViewData["Title"]      = "Nurses";
        ViewData["ActivePage"] = "Nurses";
        return View(nurses);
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

        ViewData["ActivePage"] = "Nurses";
        return View(new StaffDetailViewModel
        {
            Staff          = staff,
            EmployeeRecord = employeeRecord,
            Appointments   = [],
            Encounters     = await encounterService.GetAllAsync(attendingDoctorId: id, cancellationToken: ct),
            LeaveRequests  = leaveRequests
        });
    }

    [HttpPost("create")]
    public async Task<IActionResult> Create([FromForm] RegisterRequest request, CancellationToken ct)
    {
        ModelState.Remove(nameof(RegisterRequest.Role)); // set here, not by the form
        var result = await RunAsync(() => userService.RegisterAsync(request with { Role = UserRoles.Nurse }, ct),
            "Failed to create nurse account. Username may already be taken.");

        if (result.Ok)
            TempData["SuccessMessage"] = "Nurse account created successfully.";
        else
            TempData["Error"] = result.Error;

        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct)
    {
        var nurse  = await userService.GetByIdAsync(id, ct);
        if (nurse is null) return NotFound();

        ViewData["ActivePage"] = "Nurses";
        ViewData["NurseId"] = id;
        ViewData["NurseName"] = $"{nurse.FirstName} {nurse.LastName}".Trim().Length > 0
            ? $"{nurse.FirstName} {nurse.LastName}".Trim()
            : nurse.Username;

        return View(new UpdateUserProfileRequest(
            nurse.FirstName, nurse.LastName, nurse.PhoneNumber,
            nurse.AddressLine1, nurse.City, nurse.PostalCode, nurse.Country,
            nurse.Specialization, nurse.LicenseNumber, nurse.Bio));
    }

    [HttpPost("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, [FromForm] UpdateUserProfileRequest request, CancellationToken ct)
    {
        await RunWithToastAsync(() => userService.UpdateProfileAsync(id, request, ct),
            "Failed to update nurse profile.", "Nurse profile updated.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:guid}/toggle")]
    public async Task<IActionResult> Toggle(Guid id, CancellationToken ct)
    {
        await RunWithToastAsync(() => userService.ToggleActiveAsync(id, ct),
            "Failed to update nurse status.", "Nurse status updated.");
        return RedirectToAction(nameof(Index));
    }
}
