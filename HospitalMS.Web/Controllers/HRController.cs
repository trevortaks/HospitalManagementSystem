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
    public async Task<IActionResult> Employees([FromQuery] ListQuery query, [FromQuery] Guid? departmentId, CancellationToken ct)
    {
        var client = Api();
        var page = GetPageAsync<EmployeeRecordResponse>(client, "/api/hr/employees/search", query, ct, ("departmentId", departmentId?.ToString()));
        var departments = client.GetFromJsonAsync<List<DepartmentResponse>>("/api/hr/departments", ct);
        // Only people without a record yet can be added.
        var missing = client.GetFromJsonAsync<List<StaffMember>>("/api/hr/employees/missing", ct);
        await Task.WhenAll(page, departments, missing);
        ViewData["Departments"] = await departments;
        ViewData["StaffWithoutRecord"] = await missing;
        return View(await page);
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
    public async Task<IActionResult> Leave([FromQuery] ListQuery query, CancellationToken ct) =>
        View(await GetPageAsync<LeaveRequestResponse>(Api(), "/api/hr/leave-requests/search", query, ct));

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
