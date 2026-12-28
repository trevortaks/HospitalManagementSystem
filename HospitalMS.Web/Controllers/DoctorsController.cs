using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("doctors")]
[RequireSession]
public sealed class DoctorsController(IHttpClientFactory f) : AppController(f)
{

    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] ListQuery query, CancellationToken ct) =>
        View(await GetStaffListAsync(UserRoles.Doctor, query, ct));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        var client = Api();

        var staffTask       = client.GetFromJsonAsync<UserSummary>($"/api/users/{id}", ct);
        var appointmentsTask= client.GetFromJsonAsync<PagedResult<AppointmentResponse>>($"/api/appointments/search?doctorUserId={id}&pageSize=10", ct);
        var encountersTask  = client.GetFromJsonAsync<PagedResult<EncounterResponse>>($"/api/encounters/search?doctorId={id}&pageSize=10", ct);
        var employeesTask   = client.GetFromJsonAsync<IReadOnlyList<EmployeeRecordResponse>>($"/api/hr/employees?userId={id}", ct);

        await Task.WhenAll(staffTask, appointmentsTask, encountersTask, employeesTask);

        var staff = await staffTask;
        if (staff is null) return NotFound();

        var employeeRecord = (await employeesTask ?? []).FirstOrDefault();

        var leaveRequests = employeeRecord is null ? null : await client.GetFromJsonAsync<PagedResult<LeaveRequestResponse>>(
            $"/api/hr/leave-requests/search?employeeRecordId={employeeRecord.Id}&pageSize=10", ct);

        ViewData["ActivePage"] = "Doctors";
        return View(new StaffDetailViewModel
        {
            Staff          = staff,
            EmployeeRecord = employeeRecord,
            Appointments   = await appointmentsTask,
            Encounters     = (await encountersTask)!,
            LeaveRequests  = leaveRequests
        });
    }

    [HttpPost("create")]
    public async Task<IActionResult> Create([FromForm] RegisterRequest request, CancellationToken ct)
    {
        var client   = Api();
        var payload  = request with { Role = UserRoles.Doctor };
        var response = await client.PostAsJsonAsync("/api/users", payload, ct);

        if (!response.IsSuccessStatusCode)
            TempData["Error"] = await ApiErrorAsync(response, "The doctor account could not be created.", ct);
        else
            TempData["SuccessMessage"] = "Doctor account created successfully.";

        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct)
    {
        var client = Api();
        var doctor = await client.GetFromJsonAsync<UserSummary>($"/api/users/{id}", ct);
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
        var client = Api();
        var response = await client.PutAsJsonAsync($"/api/users/{id}/profile", request, ct);

        if (!response.IsSuccessStatusCode)
            TempData["Error"] = "Failed to update doctor profile.";
        else
            TempData["SuccessMessage"] = "Doctor profile updated.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:guid}/toggle")]
    public async Task<IActionResult> Toggle(Guid id, CancellationToken ct)
    {
        var client = Api();
        await client.PostAsJsonAsync($"/api/users/{id}/toggle-active", new { }, ct);
        TempData["SuccessMessage"] = "Doctor status updated.";
        return RedirectToAction(nameof(Index));
    }

}
