using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("inventory")]
[Authorize]
public sealed class InventoryController(IInventoryService inventoryService, IUserService userService) : AppController
{
    [HttpGet("categories")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> Categories(CancellationToken cancellationToken)
    {
        var cats = await inventoryService.GetAllCategoriesAsync(cancellationToken: cancellationToken);
        ViewData["Title"] = "Inventory Categories";
        ViewData["ActivePage"] = "Inventory";
        return View(cats);
    }

    [HttpGet("categories/create")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
    public IActionResult CreateCategory()
    {
        ViewData["Title"] = "Create Category";
        ViewData["ActivePage"] = "Inventory";
        return View();
    }

    [HttpPost("categories/create")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> CreateCategory(CreateInventoryCategoryRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => inventoryService.CreateCategoryAsync(request, cancellationToken), "Failed to create category.");
        if (result.Ok) return RedirectToAction(nameof(Categories));

        ViewData["Error"] = result.Error;
        ViewData["Title"] = "Create Category";
        ViewData["ActivePage"] = "Inventory";
        return View(request);
    }

    [HttpPost("categories/{id:guid}/toggle")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> ToggleCategory(Guid id, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => inventoryService.ToggleCategoryActiveAsync(id, cancellationToken), "Failed to update category.");
        return RedirectToAction(nameof(Categories));
    }

    [HttpGet("items")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist, UserRoles.Nurse)]
    public async Task<IActionResult> Items([FromQuery] Guid? categoryId, [FromQuery] bool? lowStockOnly, CancellationToken cancellationToken)
    {
        var items = await inventoryService.GetAllItemsAsync(categoryId, lowStockOnly == true ? true : null, cancellationToken);
        var cats = await inventoryService.GetAllCategoriesAsync(true, cancellationToken);

        ViewBag.Categories = cats;
        ViewBag.CategoryId = categoryId;
        ViewBag.LowStockOnly = lowStockOnly;
        ViewData["Title"] = "Inventory Items";
        ViewData["ActivePage"] = "Inventory";
        return View(items);
    }

    [HttpGet("items/{id:guid}")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist, UserRoles.Nurse)]
    public async Task<IActionResult> ItemDetail(Guid id, CancellationToken cancellationToken)
    {
        var item = await inventoryService.GetItemByIdAsync(id, cancellationToken);
        if (item is null) return NotFound();

        ViewBag.Transactions = await inventoryService.GetTransactionsByItemAsync(id, cancellationToken);
        ViewBag.Staff = await userService.GetAllAsync(cancellationToken);
        ViewData["Title"] = item.Name;
        ViewData["ActivePage"] = "Inventory";
        return View(item);
    }

    [HttpGet("items/create")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> CreateItem(CancellationToken cancellationToken)
    {
        ViewBag.Categories = await inventoryService.GetAllCategoriesAsync(true, cancellationToken);
        ViewData["Title"] = "Create Item";
        ViewData["ActivePage"] = "Inventory";
        return View();
    }

    [HttpPost("items/create")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> CreateItem(CreateInventoryItemRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => inventoryService.CreateItemAsync(request, cancellationToken), "Failed to create item.");
        if (result.Ok) return RedirectToAction(nameof(ItemDetail), new { id = result.Value!.Id });

        ViewBag.Categories = await inventoryService.GetAllCategoriesAsync(true, cancellationToken);
        ViewData["Error"] = result.Error;
        ViewData["Title"] = "Create Item";
        ViewData["ActivePage"] = "Inventory";
        return View(request);
    }

    [HttpPost("items/{id:guid}/stock-in")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> StockIn(Guid id, StockInRequest request, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => inventoryService.StockInAsync(request with { ItemId = id }, cancellationToken), "Failed to record stock in.");
        return RedirectToAction(nameof(ItemDetail), new { id });
    }

    [HttpPost("items/{id:guid}/stock-out")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist, UserRoles.Nurse)]
    public async Task<IActionResult> StockOut(Guid id, StockOutRequest request, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => inventoryService.StockOutAsync(request with { ItemId = id }, cancellationToken), "Failed to record stock out.");
        return RedirectToAction(nameof(ItemDetail), new { id });
    }

    [HttpPost("items/{id:guid}/adjust")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> AdjustStock(Guid id, AdjustStockRequest request, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => inventoryService.AdjustStockAsync(request with { ItemId = id }, cancellationToken), "Failed to adjust stock.");
        return RedirectToAction(nameof(ItemDetail), new { id });
    }

    [HttpPost("items/{id:guid}/toggle")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> ToggleItem(Guid id, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => inventoryService.ToggleItemActiveAsync(id, cancellationToken), "Failed to update item.");
        return RedirectToAction(nameof(ItemDetail), new { id });
    }
}
