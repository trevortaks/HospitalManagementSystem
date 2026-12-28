using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("inventory")]
[RequireSession]
public sealed class InventoryController(IHttpClientFactory f) : AppController(f)
{

    [HttpGet("categories")]
    public async Task<IActionResult> Categories(CancellationToken cancellationToken)
    {
        var client = Api();
        var cats = await client.GetFromJsonAsync<IReadOnlyList<InventoryCategoryResponse>>(
            "/api/inventory/categories", cancellationToken) ?? [];

        ViewData["Title"] = "Inventory Categories";
        ViewData["ActivePage"] = "Inventory";
        return View(cats);
    }

    [HttpGet("categories/create")]
    public IActionResult CreateCategory()
    {
        ViewData["Title"] = "Create Category";
        ViewData["ActivePage"] = "Inventory";
        return View();
    }

    [HttpPost("categories/create")]
    public async Task<IActionResult> CreateCategory(CreateInventoryCategoryRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PostAsJsonAsync("/api/inventory/categories", request, cancellationToken);
        if (response.IsSuccessStatusCode) return RedirectToAction(nameof(Categories));

        ViewData["Error"] = await response.Content.ReadAsStringAsync(cancellationToken);
        ViewData["Title"] = "Create Category";
        ViewData["ActivePage"] = "Inventory";
        return View(request);
    }

    [HttpPost("categories/{id:guid}/toggle")]
    public async Task<IActionResult> ToggleCategory(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        await client.PatchAsync($"/api/inventory/categories/{id}/toggle-active", null, cancellationToken);
        return RedirectToAction(nameof(Categories));
    }

    [HttpGet("items")]
    public async Task<IActionResult> Items([FromQuery] Guid? categoryId, [FromQuery] bool? lowStockOnly, CancellationToken cancellationToken)
    {
        var client = Api();

        var qs = new List<string>();
        if (categoryId.HasValue) qs.Add($"categoryId={categoryId}");
        if (lowStockOnly == true) qs.Add("lowStockOnly=true");
        var url = "/api/inventory/items" + (qs.Any() ? "?" + string.Join("&", qs) : "");

        var items = await client.GetFromJsonAsync<IReadOnlyList<InventoryItemResponse>>(url, cancellationToken) ?? [];
        var cats = await GetIfAllowedAsync<IReadOnlyList<InventoryCategoryResponse>>(
            client, "/api/inventory/categories?activeOnly=true", cancellationToken) ?? [];

        ViewBag.Categories = cats;
        ViewBag.CategoryId = categoryId;
        ViewBag.LowStockOnly = lowStockOnly;
        ViewData["Title"] = "Inventory Items";
        ViewData["ActivePage"] = "Inventory";
        return View(items);
    }

    [HttpGet("items/{id:guid}")]
    public async Task<IActionResult> ItemDetail(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        var itemResponse = await client.GetAsync($"/api/inventory/items/{id}", cancellationToken);
        if (!itemResponse.IsSuccessStatusCode) return NotFound();
        var item = await itemResponse.Content.ReadFromJsonAsync<InventoryItemResponse>(cancellationToken);
        if (item is null) return NotFound();

        var txs = await client.GetFromJsonAsync<IReadOnlyList<StockTransactionResponse>>(
            $"/api/inventory/items/{id}/transactions", cancellationToken) ?? [];

        ViewBag.Transactions = txs;
        ViewBag.Stock = await client.GetFromJsonAsync<StockLevel>($"/api/inventory/items/{id}/stock", cancellationToken);
        ViewData["Title"] = item.Name;
        ViewData["ActivePage"] = "Inventory";
        return View(item);
    }

    [HttpGet("items/create")]
    [RequireSession(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> CreateItem(CancellationToken cancellationToken)
    {
        var client = Api();
        var cats = await client.GetFromJsonAsync<IReadOnlyList<InventoryCategoryResponse>>(
            "/api/inventory/categories?activeOnly=true", cancellationToken) ?? [];

        ViewBag.Categories = cats;
        ViewData["Title"] = "Create Item";
        ViewData["ActivePage"] = "Inventory";
        return View();
    }

    [HttpPost("items/create")]
    [RequireSession(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> CreateItem(CreateInventoryItemRequest request, CancellationToken cancellationToken)
    {
        var client = Api();
        var response = await client.PostAsJsonAsync("/api/inventory/items", request, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            var item = await response.Content.ReadFromJsonAsync<InventoryItemResponse>(cancellationToken);
            return RedirectToAction(nameof(ItemDetail), new { id = item!.Id });
        }

        var cats = await client.GetFromJsonAsync<IReadOnlyList<InventoryCategoryResponse>>(
            "/api/inventory/categories?activeOnly=true", cancellationToken) ?? [];
        ViewBag.Categories = cats;
        ViewData["Error"] = await response.Content.ReadAsStringAsync(cancellationToken);
        ViewData["Title"] = "Create Item";
        ViewData["ActivePage"] = "Inventory";
        return View(request);
    }

    // Stock movements are signed by the signed-in user.

    [HttpPost("items/{id:guid}/stock-in")]
    [RequireSession(UserRoles.Admin, UserRoles.Pharmacist)]
    public Task<IActionResult> StockIn(Guid id, int quantity, string? batchNumber, DateOnly? expiryDate, string? notes, CancellationToken cancellationToken) =>
        MoveStockAsync(id, "stock-in", new StockInRequest(id, quantity, UserId!.Value, notes, BatchNumber: batchNumber, ExpiryDate: expiryDate), "Stock received.", cancellationToken);

    [HttpPost("items/{id:guid}/stock-out")]
    [RequireSession(UserRoles.Admin, UserRoles.Pharmacist, UserRoles.Nurse)]
    public Task<IActionResult> StockOut(Guid id, int quantity, Guid? batchId, string? notes, CancellationToken cancellationToken) =>
        MoveStockAsync(id, "stock-out", new StockOutRequest(id, quantity, UserId!.Value, notes, BatchId: batchId), "Stock issued.", cancellationToken);

    [HttpPost("items/{id:guid}/adjust")]
    [RequireSession(UserRoles.Admin, UserRoles.Pharmacist)]
    public Task<IActionResult> AdjustStock(Guid id, int newQuantity, Guid? batchId, string? notes, CancellationToken cancellationToken) =>
        MoveStockAsync(id, "adjust", new AdjustStockRequest(id, newQuantity, UserId!.Value, notes, batchId), "Stock corrected.", cancellationToken);

    private async Task<IActionResult> MoveStockAsync<T>(Guid id, string action, T request, string done, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Check the quantity and the date.";
            return RedirectToAction(nameof(ItemDetail), new { id });
        }
        using var response = await Api().PostAsJsonAsync($"/api/inventory/items/{action}", request, cancellationToken);
        if (response.IsSuccessStatusCode) TempData["SuccessMessage"] = done;
        else TempData["Error"] = await ApiErrorAsync(response, "The stock could not be changed.", cancellationToken);
        return RedirectToAction(nameof(ItemDetail), new { id });
    }

    /// <summary>Shortages that need a correction, and batches that expire.</summary>
    [HttpGet("checks")]
    [RequireSession(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> Checks([FromQuery] int days = 90, [FromQuery] bool resolved = false, CancellationToken cancellationToken = default)
    {
        var client = Api();
        var shortages = client.GetFromJsonAsync<IReadOnlyList<StockShortageResponse>>($"/api/inventory/shortages?resolved={resolved}", cancellationToken);
        var expiring = client.GetFromJsonAsync<IReadOnlyList<StockBatchResponse>>($"/api/inventory/expiring?days={days}", cancellationToken);
        return View(new StockChecksPage(await shortages ?? [], await expiring ?? [], days, resolved));
    }

    [HttpPost("shortages/{id:guid}/resolve")]
    [RequireSession(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> ResolveShortage(Guid id, string? resolution, int? countedStock, CancellationToken cancellationToken)
    {
        using var response = await Api().PostAsJsonAsync($"/api/inventory/shortages/{id}/resolve", new ResolveShortageRequest(resolution, countedStock), cancellationToken);
        if (response.IsSuccessStatusCode) TempData["SuccessMessage"] = countedStock is null ? "Shortage settled." : "Stock corrected and shortage settled.";
        else TempData["Error"] = await ApiErrorAsync(response, "The shortage could not be settled.", cancellationToken);
        return RedirectToAction(nameof(Checks));
    }

    [HttpPost("items/{id:guid}/toggle")]
    public async Task<IActionResult> ToggleItem(Guid id, CancellationToken cancellationToken)
    {
        var client = Api();
        await client.PatchAsync($"/api/inventory/items/{id}/toggle-active", null, cancellationToken);
        return RedirectToAction(nameof(ItemDetail), new { id });
    }

}
