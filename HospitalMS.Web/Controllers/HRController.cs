using HospitalMS.Business.Models;
using HospitalMS.Data.Persistence.Entities;
using HospitalMS.Web.Filters;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("hr")]
[RequireSession]
public sealed class HRController(IHttpClientFactory f) : AppController(f)
{

    [HttpGet("")]
    public async Task<IActionResult> Employees(
        [FromQuery] string? status, [FromQuery] Guid? departmentId, CancellationToken ct)
    {
        var client = Api();
        var qs = new List<string>();
        if (!string.IsNullOrEmpty(status))   qs.Add($"status={Uri.EscapeDataString(status)}");
        if (departmentId.HasValue)           qs.Add($"departmentId={departmentId}");

        var url       = "/api/hr/employees" + (qs.Count > 0 ? "?" + string.Join("&", qs) : "");
        var employees = await client.GetFromJsonAsync<List<EmployeeRecordResponse>>(url, ct) ?? [];
        var depts     = await client.GetFromJsonAsync<List<DepartmentResponse>>("/api/hr/departments", ct) ?? [];

        // Only people without a record yet can be added.
        var recorded = qs.Count == 0
            ? employees
            : await client.GetFromJsonAsync<List<EmployeeRecordResponse>>("/api/hr/employees", ct) ?? [];
        var recordedIds = recorded.Select(e => e.UserId).ToHashSet();
        ViewData["StaffWithoutRecord"] = (await GetStaffAsync(client, ct)).Where(s => !recordedIds.Contains(s.Id)).ToList();

        ViewData["Title"]             = "Employees";
        ViewData["ActivePage"]        = "HR";
        ViewData["CurrentStatus"]     = status;
        ViewData["CurrentDepartment"] = departmentId;
        ViewData["Departments"]       = depts;
        return View(employees);
    }

    [HttpGet("departments")]
    public async Task<IActionResult> Departments(CancellationToken ct)
    {
        var client = Api();
        var depts  = await client.GetFromJsonAsync<List<DepartmentResponse>>("/api/hr/departments", ct) ?? [];

        ViewData["Title"]      = "Departments";
        ViewData["ActivePage"] = "HR";
        return View(depts);
    }

    [HttpGet("leave")]
    public async Task<IActionResult> Leave([FromQuery] string? status, CancellationToken ct)
    {
        var client = Api();
        var qs     = string.IsNullOrEmpty(status) ? "" : $"?status={Uri.EscapeDataString(status)}";
        var leaves = await client.GetFromJsonAsync<List<LeaveRequestResponse>>($"/api/hr/leave-requests{qs}", ct) ?? [];

        var employees = await client.GetFromJsonAsync<List<EmployeeRecordResponse>>("/api/hr/employees", ct) ?? [];
        ViewData["Employees"] = employees.Where(e => e.Status != EmployeeStatus.Terminated)
            .OrderBy(e => e.FullName, StringComparer.OrdinalIgnoreCase).ToList();

        ViewData["Title"]         = "Leave Requests";
        ViewData["ActivePage"]    = "HR";
        ViewData["CurrentStatus"] = status;
        return View(leaves);
    }

    [HttpPost("departments/create")]
    public async Task<IActionResult> CreateDepartment([FromForm] CreateDepartmentRequest request, CancellationToken ct)
    {
        var client = Api();
        await client.PostAsJsonAsync("/api/hr/departments", request, ct);
        return RedirectToAction(nameof(Departments));
    }

    [HttpPost("departments/{id:guid}/toggle")]
    public async Task<IActionResult> ToggleDepartment(Guid id, CancellationToken ct)
    {
        var client = Api();
        await client.PostAsJsonAsync($"/api/hr/departments/{id}/toggle-active", new { }, ct);
        return RedirectToAction(nameof(Departments));
    }

    [HttpPost("employees/create")]
    public async Task<IActionResult> CreateEmployee([FromForm] CreateEmployeeRecordRequest request, CancellationToken ct)
    {
        var client = Api();
        var response = await client.PostAsJsonAsync("/api/hr/employees", request, ct);
        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = "Employee record added.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "The employee record could not be added.", ct);
        return RedirectToAction(nameof(Employees));
    }

    [HttpPost("employees/{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromForm] UpdateEmployeeStatusRequest request, CancellationToken ct)
    {
        var client = Api();
        await client.PostAsJsonAsync($"/api/hr/employees/{id}/status", request, ct);
        return RedirectToAction(nameof(Employees));
    }

    [HttpPost("leave/create")]
    public async Task<IActionResult> CreateLeave([FromForm] CreateLeaveRequestRequest request, CancellationToken ct)
    {
        var client = Api();
        var response = await client.PostAsJsonAsync("/api/hr/leave-requests", request, ct);
        if (response.IsSuccessStatusCode)
            TempData["SuccessMessage"] = "Leave requested.";
        else
            TempData["Error"] = await ApiErrorAsync(response, "The leave request could not be saved.", ct);
        return RedirectToAction(nameof(Leave));
    }

    [HttpPost("leave/{id:guid}/review")]
    public async Task<IActionResult> ReviewLeave(Guid id, [FromForm] ReviewLeaveRequestRequest request, CancellationToken ct)
    {
        var client = Api();
        using var response = await client.PostAsJsonAsync($"/api/hr/leave-requests/{id}/review", request, ct);
        if (!response.IsSuccessStatusCode)
        {
            TempData["Error"] = await ApiErrorAsync(response, "The leave request could not be reviewed.", ct);
            return RedirectToAction(nameof(Leave));
        }
        var leave = (await response.Content.ReadFromJsonAsync<LeaveRequestResponse>(ct))!;
        TempData["SuccessMessage"] = (request.Approved ? "Leave approved." : "Leave rejected.") + (leave.AffectedAppointments switch
        {
            0 => "",
            1 => " 1 booked appointment falls in this time. It stays booked; reception can reschedule it under Doctor Schedules.",
            var n => $" {n} booked appointments fall in this time. They stay booked; reception can reschedule them under Doctor Schedules."
        });
        return RedirectToAction(nameof(Leave));
    }

    [HttpPost("leave/{id:guid}/cancel")]
    public async Task<IActionResult> CancelLeave(Guid id, CancellationToken ct)
    {
        var client = Api();
        await client.PostAsJsonAsync($"/api/hr/leave-requests/{id}/cancel", new { }, ct);
        return RedirectToAction(nameof(Leave));
    }

}
