using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("facilities")]
[Authorize]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Nurse, UserRoles.Doctor)]
public sealed class FacilitiesController(IFacilitiesService facilitiesService, IUserService userService) : AppController
{
    [HttpGet("rooms")]
    public async Task<IActionResult> Rooms(CancellationToken ct)
    {
        var rooms = await facilitiesService.GetAllRoomsAsync(cancellationToken: ct);
        ViewData["Title"]      = "Rooms";
        ViewData["ActivePage"] = "Facilities";
        return View(rooms);
    }

    [HttpPost("rooms/create")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> CreateRoom(
        [FromForm] string Name, [FromForm] string RoomNumber, [FromForm] string RoomType,
        [FromForm] int FloorNumber, [FromForm] string? Building, [FromForm] int CapacityPersons,
        [FromForm] string? Notes, CancellationToken ct)
    {
        var request = new CreateRoomRequest(Name, RoomNumber, RoomType, FloorNumber, Building, CapacityPersons, Notes);
        await RunWithToastAsync(() => facilitiesService.CreateRoomAsync(request, ct), "Failed to create room.");
        return RedirectToAction(nameof(Rooms));
    }

    [HttpPost("rooms/{id:guid}/toggle")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> ToggleRoom(Guid id, CancellationToken ct)
    {
        await RunWithToastAsync(() => facilitiesService.ToggleRoomActiveAsync(id, ct), "Failed to update room.");
        return RedirectToAction(nameof(Rooms));
    }

    [HttpGet("equipment")]
    public async Task<IActionResult> Equipment([FromQuery] string? status, CancellationToken ct)
    {
        var equipment = await facilitiesService.GetAllEquipmentAsync(string.IsNullOrWhiteSpace(status) ? null : status, ct);
        var rooms     = await facilitiesService.GetAllRoomsAsync(true, ct);

        ViewBag.Status = status;
        ViewBag.Rooms  = rooms;
        ViewData["Title"]      = "Equipment";
        ViewData["ActivePage"] = "Facilities";
        return View(equipment);
    }

    [HttpPost("equipment/create")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> CreateEquipment(
        [FromForm] string Name, [FromForm] string Code, [FromForm] string EquipmentType,
        [FromForm] string? SerialNumber, [FromForm] string? Manufacturer, [FromForm] string? Model,
        [FromForm] Guid? LocationRoomId, [FromForm] string? Notes, CancellationToken ct)
    {
        var request = new CreateEquipmentRequest(Name, Code, EquipmentType, SerialNumber,
            Manufacturer, Model, LocationRoomId, Notes: Notes);
        await RunWithToastAsync(() => facilitiesService.CreateEquipmentAsync(request, ct), "Failed to add equipment.");
        return RedirectToAction(nameof(Equipment));
    }

    [HttpPost("equipment/{id:guid}/status")]
    public async Task<IActionResult> UpdateEquipmentStatus(Guid id, [FromForm] string Status, CancellationToken ct)
    {
        await RunWithToastAsync(
            () => facilitiesService.UpdateEquipmentStatusAsync(id, new UpdateEquipmentStatusRequest(Status), ct),
            "Failed to update equipment status.");
        return RedirectToAction(nameof(Equipment));
    }

    [HttpGet("maintenance")]
    public async Task<IActionResult> MaintenanceRequests([FromQuery] string? status, CancellationToken ct)
    {
        var requests  = await facilitiesService.GetAllRequestsAsync(string.IsNullOrWhiteSpace(status) ? null : status, ct);

        ViewBag.Status    = status;
        ViewBag.Rooms     = await facilitiesService.GetAllRoomsAsync(true, ct);
        ViewBag.Equipment = await facilitiesService.GetAllEquipmentAsync(cancellationToken: ct);
        ViewBag.Staff     = await userService.GetAllAsync(ct);
        ViewData["Title"]      = "Maintenance Requests";
        ViewData["ActivePage"] = "Facilities";
        return View(requests);
    }

    [HttpPost("maintenance/create")]
    public async Task<IActionResult> CreateMaintenanceRequest(
        [FromForm] string Title, [FromForm] string Description, [FromForm] Guid RequestedByUserId,
        [FromForm] string RequestType, [FromForm] string Priority,
        [FromForm] Guid? RoomId, [FromForm] Guid? EquipmentId, CancellationToken ct)
    {
        var request = new CreateMaintenanceRequestRequest(
            Title, Description, RequestedByUserId, RequestType, Priority, RoomId, EquipmentId);
        await RunWithToastAsync(() => facilitiesService.CreateRequestAsync(request, ct), "Failed to create maintenance request.");
        return RedirectToAction(nameof(MaintenanceRequests));
    }

    [HttpPost("maintenance/{id:guid}/assign")]
    public async Task<IActionResult> AssignRequest(Guid id, [FromForm] Guid AssignedToUserId, CancellationToken ct)
    {
        await RunWithToastAsync(
            () => facilitiesService.AssignRequestAsync(id, new AssignMaintenanceRequestRequest(AssignedToUserId), ct),
            "Failed to assign request.");
        return RedirectToAction(nameof(MaintenanceRequests));
    }

    [HttpPost("maintenance/{id:guid}/resolve")]
    public async Task<IActionResult> ResolveRequest(Guid id, [FromForm] string ResolutionNotes, CancellationToken ct)
    {
        await RunWithToastAsync(
            () => facilitiesService.ResolveRequestAsync(id, new ResolveMaintenanceRequestRequest(ResolutionNotes), ct),
            "Failed to resolve request.");
        return RedirectToAction(nameof(MaintenanceRequests));
    }

    [HttpPost("maintenance/{id:guid}/close")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> CloseRequest(Guid id, CancellationToken ct)
    {
        await RunWithToastAsync(() => facilitiesService.CloseRequestAsync(id, ct), "Failed to close request.");
        return RedirectToAction(nameof(MaintenanceRequests));
    }
}
