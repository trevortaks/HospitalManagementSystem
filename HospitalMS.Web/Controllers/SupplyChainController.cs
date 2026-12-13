using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("supply-chain")]
[Authorize]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist, UserRoles.AccountsManager)]
public sealed class SupplyChainController(
    ISupplyChainService supplyChainService,
    IInventoryService inventoryService,
    IUserService userService) : AppController
{
    // ── Suppliers ─────────────────────────────────────────────────────────────

    [HttpGet("suppliers")]
    public async Task<IActionResult> Suppliers(CancellationToken cancellationToken)
    {
        var suppliers = await supplyChainService.GetAllSuppliersAsync(cancellationToken: cancellationToken);
        ViewData["Title"] = "Suppliers";
        ViewData["ActivePage"] = "SupplyChain";
        return View(suppliers);
    }

    [HttpGet("suppliers/create")]
    [RoleBasedAuth(UserRoles.Admin)]
    public IActionResult CreateSupplier()
    {
        ViewData["Title"] = "Add Supplier";
        ViewData["ActivePage"] = "SupplyChain";
        return View();
    }

    [HttpPost("suppliers/create")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> CreateSupplier(CreateSupplierRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => supplyChainService.CreateSupplierAsync(request, cancellationToken), "Failed to add supplier.");
        if (result.Ok) return RedirectToAction(nameof(Suppliers));

        ViewData["Error"] = result.Error;
        ViewData["Title"] = "Add Supplier";
        ViewData["ActivePage"] = "SupplyChain";
        return View(request);
    }

    [HttpPost("suppliers/{id:guid}/toggle")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> ToggleSupplier(Guid id, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => supplyChainService.ToggleSupplierActiveAsync(id, cancellationToken), "Failed to update supplier.");
        return RedirectToAction(nameof(Suppliers));
    }

    // ── Purchase Orders ───────────────────────────────────────────────────────

    [HttpGet("purchase-orders")]
    public async Task<IActionResult> PurchaseOrders([FromQuery] string? status, [FromQuery] int? page, CancellationToken cancellationToken)
    {
        var orders = await supplyChainService.GetPurchaseOrdersPageAsync(
            string.IsNullOrWhiteSpace(status) ? null : status, new PageRequest(page), cancellationToken);

        ViewBag.Status = status;
        ViewData["Title"] = "Purchase Orders";
        ViewData["ActivePage"] = "SupplyChain";
        return View(orders);
    }

    [HttpGet("purchase-orders/create")]
    public async Task<IActionResult> CreatePurchaseOrder(CancellationToken cancellationToken)
    {
        ViewBag.Suppliers = await supplyChainService.GetAllSuppliersAsync(true, cancellationToken);
        ViewBag.Items = await inventoryService.GetAllItemsAsync(cancellationToken: cancellationToken);
        ViewBag.Staff = await userService.GetAllAsync(cancellationToken);
        ViewData["Title"] = "Create Purchase Order";
        ViewData["ActivePage"] = "SupplyChain";
        return View();
    }

    [HttpPost("purchase-orders/create")]
    public async Task<IActionResult> CreatePurchaseOrder(
        [FromForm] Guid SupplierId,
        [FromForm] Guid OrderedByUserId,
        [FromForm] string? Notes,
        [FromForm] DateTime? ExpectedDeliveryDate,
        [FromForm] List<Guid> ItemIds,
        [FromForm] List<int> Quantities,
        [FromForm] List<decimal> UnitCosts,
        CancellationToken cancellationToken)
    {
        var lines = ItemIds
            .Select((id, i) => new CreatePurchaseOrderLineRequest(id, Quantities[i], UnitCosts[i]))
            .Where(l => l.QuantityOrdered > 0)
            .ToList();

        var request = new CreatePurchaseOrderRequest(SupplierId, OrderedByUserId, lines, Notes, ExpectedDeliveryDate);
        var result = await RunAsync(() => supplyChainService.CreatePurchaseOrderAsync(request, cancellationToken), "Failed to create purchase order.");
        if (result.Ok) return RedirectToAction(nameof(PurchaseOrderDetail), new { id = result.Value!.Id });

        TempData["Error"] = result.Error;
        return RedirectToAction(nameof(CreatePurchaseOrder));
    }

    [HttpGet("purchase-orders/{id:guid}")]
    public async Task<IActionResult> PurchaseOrderDetail(Guid id, CancellationToken cancellationToken)
    {
        var po = await supplyChainService.GetPurchaseOrderByIdAsync(id, cancellationToken);
        if (po is null) return NotFound();

        ViewBag.Receipts = await supplyChainService.GetReceiptsByPurchaseOrderAsync(id, cancellationToken);
        ViewBag.Staff = await userService.GetAllAsync(cancellationToken);
        ViewData["Title"] = po.OrderNumber;
        ViewData["ActivePage"] = "SupplyChain";
        return View(po);
    }

    [HttpPost("purchase-orders/{id:guid}/submit")]
    public async Task<IActionResult> SubmitOrder(Guid id, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => supplyChainService.SubmitPurchaseOrderAsync(id, cancellationToken), "Failed to submit purchase order.");
        return RedirectToAction(nameof(PurchaseOrderDetail), new { id });
    }

    [HttpPost("purchase-orders/{id:guid}/approve")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> ApproveOrder(Guid id, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => supplyChainService.ApprovePurchaseOrderAsync(id, cancellationToken), "Failed to approve purchase order.");
        return RedirectToAction(nameof(PurchaseOrderDetail), new { id });
    }

    [HttpPost("purchase-orders/{id:guid}/cancel")]
    public async Task<IActionResult> CancelOrder(Guid id, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => supplyChainService.CancelPurchaseOrderAsync(id, cancellationToken), "Failed to cancel purchase order.");
        return RedirectToAction(nameof(PurchaseOrderDetail), new { id });
    }

    [HttpPost("purchase-orders/{id:guid}/receive")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> ReceiveGoods(
        Guid id,
        [FromForm] Guid ReceivedByUserId,
        [FromForm] string? Notes,
        [FromForm] List<Guid> LineIds,
        [FromForm] List<int> LineQuantities,
        CancellationToken cancellationToken)
    {
        var lines = LineIds
            .Select((lineId, i) => new ReceivePOLineRequest(lineId, LineQuantities[i]))
            .Where(l => l.QuantityReceived > 0)
            .ToList();

        var request = new ReceiveGoodsRequest(id, ReceivedByUserId, lines, Notes);
        await RunWithToastAsync(() => supplyChainService.ReceiveGoodsAsync(request, cancellationToken), "Failed to receive goods.");
        return RedirectToAction(nameof(PurchaseOrderDetail), new { id });
    }
}
