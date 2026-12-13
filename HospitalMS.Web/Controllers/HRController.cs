using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("hr")]
[Authorize]
[RoleBasedAuth(UserRoles.Admin, UserRoles.HRManager)]
public sealed class HRController(IHRService hrService) : AppController
{
    [HttpGet("")]
    public async Task<IActionResult> Employees(
        [FromQuery] string? status, [FromQuery] Guid? departmentId, CancellationToken ct)
    {
        var employees = await hrService.GetEmployeesAsync(string.IsNullOrEmpty(status) ? null : status, departmentId, null, ct);
        var depts     = await hrService.GetDepartmentsAsync(ct);

        ViewData["Title"]             = "Employees";
        ViewData["ActivePage"]        = "HR";
        ViewData["CurrentStatus"]     = status;
        ViewData["CurrentDepartment"] = departmentId;
        ViewData["Departments"]       = depts.ToList();
        return View(employees.ToList());
    }

    [HttpGet("departments")]
    public async Task<IActionResult> Departments(CancellationToken ct)
    {
        var depts = await hrService.GetDepartmentsAsync(ct);
        ViewData["Title"]      = "Departments";
        ViewData["ActivePage"] = "HR";
        return View(depts.ToList());
    }

    [HttpGet("leave")]
    public async Task<IActionResult> Leave([FromQuery] string? status, CancellationToken ct)
    {
        var leaves = await hrService.GetLeaveRequestsAsync(string.IsNullOrEmpty(status) ? null : status, null, ct);
        ViewData["Title"]         = "Leave Requests";
        ViewData["ActivePage"]    = "HR";
        ViewData["CurrentStatus"] = status;
        return View(leaves.ToList());
    }

    [HttpPost("departments/create")]
    public async Task<IActionResult> CreateDepartment([FromForm] CreateDepartmentRequest request, CancellationToken ct)
    {
        await RunWithToastAsync(() => hrService.CreateDepartmentAsync(request, ct), "Failed to create department.");
        return RedirectToAction(nameof(Departments));
    }

    [HttpPost("departments/{id:guid}/toggle")]
    public async Task<IActionResult> ToggleDepartment(Guid id, CancellationToken ct)
    {
        await RunWithToastAsync(() => hrService.ToggleDepartmentActiveAsync(id, ct), "Failed to update department.");
        return RedirectToAction(nameof(Departments));
    }

    [HttpPost("employees/create")]
    public async Task<IActionResult> CreateEmployee([FromForm] CreateEmployeeRecordRequest request, CancellationToken ct)
    {
        await RunWithToastAsync(() => hrService.CreateEmployeeRecordAsync(request, ct), "Failed to create employee record.");
        return RedirectToAction(nameof(Employees));
    }

    [HttpPost("employees/{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromForm] UpdateEmployeeStatusRequest request, CancellationToken ct)
    {
        await RunWithToastAsync(() => hrService.UpdateEmployeeStatusAsync(id, request, ct), "Failed to update employee status.");
        return RedirectToAction(nameof(Employees));
    }

    [HttpPost("leave/create")]
    public async Task<IActionResult> CreateLeave([FromForm] CreateLeaveRequestRequest request, CancellationToken ct)
    {
        await RunWithToastAsync(() => hrService.CreateLeaveRequestAsync(request, ct), "Failed to create leave request.");
        return RedirectToAction(nameof(Leave));
    }

    [HttpPost("leave/{id:guid}/review")]
    public async Task<IActionResult> ReviewLeave(Guid id, [FromForm] ReviewLeaveRequestRequest request, CancellationToken ct)
    {
        if (CurrentUserId is { } reviewerId)
        {
            await RunWithToastAsync(() => hrService.ReviewLeaveRequestAsync(id, reviewerId, request, ct), "Failed to review leave request.");
        }

        return RedirectToAction(nameof(Leave));
    }

    [HttpPost("leave/{id:guid}/cancel")]
    public async Task<IActionResult> CancelLeave(Guid id, CancellationToken ct)
    {
        await RunWithToastAsync(() => hrService.CancelLeaveRequestAsync(id, ct), "Failed to cancel leave request.");
        return RedirectToAction(nameof(Leave));
    }
}
