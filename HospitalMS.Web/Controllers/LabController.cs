using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("lab")]
[Authorize]
public sealed class LabController(ILabService labService, IUserService userService) : AppController
{
    // ── Panels ───────────────────────────────────────────────────────────────

    [HttpGet("panels")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.LabTechnician, UserRoles.Radiologist)]
    public async Task<IActionResult> Panels(CancellationToken cancellationToken)
    {
        var panels = await labService.GetAllPanelsAsync(cancellationToken: cancellationToken);
        return View(panels);
    }

    [HttpGet("panels/create")]
    [RoleBasedAuth(UserRoles.Admin)]
    public IActionResult CreatePanel() =>
        View(new CreateLabOrderPanelRequest(string.Empty, string.Empty));

    [HttpPost("panels/create")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> CreatePanel(CreateLabOrderPanelRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => labService.CreatePanelAsync(request, cancellationToken), "Failed to create panel.");
        if (!result.Ok)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(request);
        }

        return RedirectToAction(nameof(Panels));
    }

    [HttpPost("panels/{id:guid}/toggle-active")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> TogglePanelActive(Guid id, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => labService.TogglePanelActiveAsync(id, cancellationToken), "Failed to update panel.");
        return RedirectToAction(nameof(Panels));
    }

    // ── Orders ───────────────────────────────────────────────────────────────

    [HttpGet("orders")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.LabTechnician)]
    public async Task<IActionResult> Orders(
        [FromQuery] Guid? patientId,
        [FromQuery] Guid? encounterId,
        [FromQuery] string? status,
        [FromQuery] int? page, CancellationToken cancellationToken)
    {
        var orders = await labService.GetOrdersPageAsync(patientId, encounterId, status, new PageRequest(page), cancellationToken);

        ViewBag.PatientId = patientId;
        ViewBag.StatusFilter = status;
        return View(orders);
    }

    [HttpGet("orders/create")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> CreateOrder(
        [FromQuery] Guid? encounterId,
        [FromQuery] Guid? patientId,
        CancellationToken cancellationToken)
    {
        await LoadOrderFormListsAsync(cancellationToken);
        ViewBag.PreselectedEncounterId = encounterId;
        ViewBag.PreselectedPatientId = patientId;

        return View(new CreateLabOrderRequest(
            encounterId ?? Guid.Empty,
            patientId ?? Guid.Empty,
            Guid.Empty, Guid.Empty));
    }

    [HttpPost("orders/create")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> CreateOrder(CreateLabOrderRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => labService.CreateOrderAsync(request, cancellationToken), "Failed to create lab order.");
        if (!result.Ok)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadOrderFormListsAsync(cancellationToken);
            return View(request);
        }

        return RedirectToAction(nameof(Orders), new { patientId = request.PatientId });
    }

    [HttpGet("orders/{id:guid}")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor, UserRoles.Nurse, UserRoles.LabTechnician)]
    public async Task<IActionResult> OrderDetail(Guid id, CancellationToken cancellationToken)
    {
        var order = await labService.GetOrderByIdAsync(id, cancellationToken);
        if (order is null) return NotFound();

        var users = await userService.GetAllAsync(cancellationToken);
        ViewBag.LabTechnicians = users.Where(u => u.Role is "LabTechnician" or "Radiologist" or "Administrator").ToList();

        return View(order);
    }

    [HttpPost("orders/{id:guid}/collect")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.LabTechnician, UserRoles.Nurse)]
    public async Task<IActionResult> CollectOrder(Guid id, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => labService.CollectOrderAsync(id, cancellationToken), "Failed to mark the sample collected.");
        return RedirectToAction(nameof(OrderDetail), new { id });
    }

    [HttpPost("orders/{id:guid}/cancel")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]
    public async Task<IActionResult> CancelOrder(Guid id, Guid? patientId, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => labService.CancelOrderAsync(id, cancellationToken), "Failed to cancel lab order.");
        return RedirectToAction(nameof(Orders), new { patientId });
    }

    [HttpPost("orders/{id:guid}/results")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.LabTechnician, UserRoles.Radiologist)]
    public async Task<IActionResult> AddResult(Guid id, AddLabResultRequest request, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => labService.AddResultAsync(id, request, cancellationToken), "Failed to add result.");
        return RedirectToAction(nameof(OrderDetail), new { id });
    }

    private async Task LoadOrderFormListsAsync(CancellationToken cancellationToken)
    {
        ViewBag.Panels = await labService.GetAllPanelsAsync(true, cancellationToken);
        var users = await userService.GetAllAsync(cancellationToken);
        ViewBag.Doctors = users.Where(u => u.Role is "Doctor" or "Administrator").ToList();
    }
}
