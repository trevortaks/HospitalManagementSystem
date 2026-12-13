using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("imaging")]
[Authorize]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.Radiologist)]
public sealed class ImagingController(IImagingService imagingService, IUserService userService) : AppController
{
    [HttpGet]
    public async Task<IActionResult> Index(
        [FromQuery] Guid? patientId,
        [FromQuery] Guid? encounterId,
        [FromQuery] string? status,
        [FromQuery] int? page, CancellationToken cancellationToken)
    {
        var requests = await imagingService.GetRequestsPageAsync(patientId, encounterId, status, new PageRequest(page), cancellationToken);

        ViewBag.PatientId = patientId;
        ViewBag.StatusFilter = status;
        return View(requests);
    }

    [HttpGet("create")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Create(
        [FromQuery] Guid? encounterId,
        [FromQuery] Guid? patientId,
        CancellationToken cancellationToken)
    {
        await LoadDoctorsAsync(cancellationToken);
        ViewBag.PreselectedEncounterId = encounterId;
        ViewBag.PreselectedPatientId = patientId;

        return View(new CreateImagingRequestRequest(
            encounterId ?? Guid.Empty,
            patientId ?? Guid.Empty,
            Guid.Empty,
            string.Empty));
    }

    [HttpPost("create")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Create(CreateImagingRequestRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => imagingService.CreateRequestAsync(request, cancellationToken), "Failed to create imaging request.");
        if (!result.Ok)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadDoctorsAsync(cancellationToken);
            return View(request);
        }

        return RedirectToAction(nameof(Index), new { patientId = request.PatientId });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> RequestDetail(Guid id, CancellationToken cancellationToken)
    {
        var request = await imagingService.GetRequestByIdAsync(id, cancellationToken);
        if (request is null) return NotFound();

        var users = await userService.GetAllAsync(cancellationToken);
        ViewBag.Radiologists = users.Where(u => u.Role is "Radiologist" or "Administrator").ToList();

        return View(request);
    }

    [HttpPost("{id:guid}/report")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Radiologist)]
    public async Task<IActionResult> CreateReport(Guid id, CreateImagingReportRequest request, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => imagingService.CreateReportAsync(id, request, cancellationToken), "Failed to save report.");
        return RedirectToAction(nameof(RequestDetail), new { id });
    }

    [HttpPost("{id:guid}/cancel")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> Cancel(Guid id, Guid? patientId, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => imagingService.CancelRequestAsync(id, cancellationToken), "Failed to cancel imaging request.");
        return RedirectToAction(nameof(Index), new { patientId });
    }

    [HttpPost("{id:guid}/status")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Radiologist)]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromForm] string status, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => imagingService.UpdateStatusAsync(id, status, cancellationToken), "Failed to update status.");
        return RedirectToAction(nameof(RequestDetail), new { id });
    }

    private async Task LoadDoctorsAsync(CancellationToken cancellationToken)
    {
        var users = await userService.GetAllAsync(cancellationToken);
        ViewBag.Doctors = users.Where(u => u.Role is "Doctor" or "Administrator").ToList();
    }
}
