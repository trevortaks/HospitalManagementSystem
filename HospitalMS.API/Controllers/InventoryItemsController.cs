using HospitalMS.API.Infrastructure;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.API.Controllers;

[ApiController]
[Route("api/inventory/items")]
[RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist, UserRoles.Nurse, UserRoles.AccountsManager)]
[RuleErrors]
public sealed class InventoryItemsController(IInventoryService inventoryService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] Guid? categoryId, [FromQuery] bool? lowStockOnly, CancellationToken cancellationToken)
    {
        var items = await inventoryService.GetAllItemsAsync(categoryId, lowStockOnly, cancellationToken);
        return Ok(items);
    }

    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] ListQuery query, [FromQuery] Guid? categoryId, [FromQuery] bool lowStockOnly, CancellationToken cancellationToken) =>
        Ok(await inventoryService.SearchItemsAsync(query, categoryId, lowStockOnly, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var item = await inventoryService.GetItemByIdAsync(id, cancellationToken);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpPost]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> Create([FromBody] CreateInventoryItemRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var item = await inventoryService.CreateItemAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = item.Id }, item);
        }
        catch (KeyNotFoundException e) { return NotFound(e.Message); }
    }

    [HttpPut("{id:guid}")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateInventoryItemRequest request, CancellationToken cancellationToken)
    {
        try { return Ok(await inventoryService.UpdateItemAsync(id, request, cancellationToken)); }
        catch (KeyNotFoundException) { return NotFound(); }
    }

    [HttpPatch("{id:guid}/toggle-active")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> ToggleActive(Guid id, CancellationToken cancellationToken)
    {
        try { return Ok(await inventoryService.ToggleItemActiveAsync(id, cancellationToken)); }
        catch (KeyNotFoundException) { return NotFound(); }
    }

    [HttpGet("{id:guid}/transactions")]
    public async Task<IActionResult> GetTransactions(Guid id, CancellationToken cancellationToken)
    {
        var txs = await inventoryService.GetTransactionsByItemAsync(id, cancellationToken);
        return Ok(txs);
    }

    [HttpGet("{id:guid}/transactions/search")]
    public async Task<IActionResult> SearchTransactions([FromQuery] ListQuery query, Guid id, CancellationToken cancellationToken) =>
        Ok(await inventoryService.SearchTransactionsAsync(id, query, cancellationToken));

    [HttpGet("{id:guid}/stock")]
    public async Task<IActionResult> GetStockLevel(Guid id, CancellationToken cancellationToken) =>
        await inventoryService.GetStockLevelAsync(id, cancellationToken) is { } level ? Ok(level) : NotFound();

    // Stock movements are signed by whoever is signed in, whatever the request says.

    [HttpPost("stock-in")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> StockIn([FromBody] StockInRequest request, CancellationToken cancellationToken) =>
        Ok(await inventoryService.StockInAsync(request with { PerformedByUserId = User.GetUserId() }, cancellationToken));

    [HttpPost("stock-out")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist, UserRoles.Nurse)]
    public async Task<IActionResult> StockOut([FromBody] StockOutRequest request, CancellationToken cancellationToken) =>
        Ok(await inventoryService.StockOutAsync(request with { PerformedByUserId = User.GetUserId() }, cancellationToken));

    [HttpPost("adjust")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.Pharmacist)]
    public async Task<IActionResult> Adjust([FromBody] AdjustStockRequest request, CancellationToken cancellationToken) =>
        Ok(await inventoryService.AdjustStockAsync(request with { PerformedByUserId = User.GetUserId() }, cancellationToken));
}
