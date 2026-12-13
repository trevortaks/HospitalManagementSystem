using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

[Route("billing")]
[Authorize]
public sealed class BillingController(
    IBillingService billingService,
    IInsuranceService insuranceService,
    IUserService userService) : AppController
{
    private static readonly string[] InvoiceReaders =
        [UserRoles.Admin, UserRoles.AccountsManager, UserRoles.Doctor, UserRoles.Receptionist];

    private static readonly string[] InsuranceRoles = [UserRoles.Admin, UserRoles.AccountsManager];

    // ── Invoices ─────────────────────────────────────────────────────────────

    [HttpGet("invoices")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.AccountsManager, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> Invoices([FromQuery] Guid? patientId, [FromQuery] string? status, [FromQuery] int? page, CancellationToken cancellationToken)
    {
        var invoices = await billingService.GetInvoicesPageAsync(patientId, status, new PageRequest(page), cancellationToken);

        ViewBag.PatientId = patientId;
        ViewBag.Status = status;
        ViewData["Title"] = "Invoices";
        ViewData["ActivePage"] = "Billing";
        return View(invoices);
    }

    [HttpGet("invoices/{id:guid}")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.AccountsManager, UserRoles.Doctor, UserRoles.Receptionist)]
    public async Task<IActionResult> InvoiceDetail(Guid id, CancellationToken cancellationToken)
    {
        var invoice = await billingService.GetInvoiceByIdAsync(id, cancellationToken);
        if (invoice is null) return NotFound();

        var canManageBilling = InAnyRole(InsuranceRoles);

        var chargeItems = canManageBilling
            ? await billingService.GetAllChargeItemsAsync(true, cancellationToken)
            : [];

        var users = await userService.GetAllAsync(cancellationToken);
        IReadOnlyList<UserSummary> accountsStaff = [.. users.Where(u => u.Role is "AccountsManager" or "Admin")];

        // Claims and policies are visible to the insurance roles only.
        IReadOnlyList<InsuranceClaimResponse> claims = [];
        IReadOnlyList<PatientInsuranceResponse> policies = [];
        if (canManageBilling)
        {
            claims = await insuranceService.GetClaimsForInvoiceAsync(id, cancellationToken);
            var allPolicies = await insuranceService.GetPatientInsuranceAsync(invoice.PatientId, cancellationToken);
            policies = [.. allPolicies.Where(p => p.IsActive).OrderByDescending(p => p.IsPrimary)];
        }

        ViewBag.ChargeItems = chargeItems;
        ViewBag.AccountsStaff = accountsStaff;
        ViewBag.Claims = claims;
        ViewBag.Policies = policies;
        ViewBag.CanManageClaims = canManageBilling;
        ViewData["Title"] = $"Invoice {invoice.InvoiceNumber}";
        ViewData["ActivePage"] = "Billing";
        return View(invoice);
    }

    [HttpGet("invoices/create")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.AccountsManager, UserRoles.Receptionist)]
    public async Task<IActionResult> CreateInvoice([FromQuery] Guid? patientId, [FromQuery] Guid? encounterId, CancellationToken cancellationToken)
    {
        var users = await userService.GetAllAsync(cancellationToken);
        IReadOnlyList<UserSummary> staff = [.. users.Where(u => u.Role is "AccountsManager" or "Admin" or "Receptionist")];

        ViewBag.Staff = staff;
        ViewBag.PreselectedPatientId = patientId;
        ViewBag.PreselectedEncounterId = encounterId;
        ViewData["Title"] = "New Invoice";
        ViewData["ActivePage"] = "Billing";
        return View();
    }

    [HttpPost("invoices/create")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.AccountsManager, UserRoles.Receptionist)]
    public async Task<IActionResult> CreateInvoice(CreateInvoiceRequest request, CancellationToken cancellationToken)
    {
        var result = await RunAsync(() => billingService.CreateInvoiceAsync(request, cancellationToken), "Failed to create invoice.");
        if (!result.Ok)
        {
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Invoices));
        }

        TempData["SuccessMessage"] = "Invoice created.";
        return RedirectToAction(nameof(InvoiceDetail), new { id = result.Value!.Id });
    }

    [HttpPost("invoices/{id:guid}/line-items")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.AccountsManager)]
    public async Task<IActionResult> AddLineItem(Guid id, [FromForm] Guid chargeItemId, [FromForm] int quantity, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(
            () => billingService.AddLineItemAsync(id, new AddLineItemRequest(chargeItemId, quantity), cancellationToken),
            "Failed to add line item.");
        return RedirectToAction(nameof(InvoiceDetail), new { id });
    }

    [HttpPost("invoices/{id:guid}/line-items/{lineItemId:guid}/remove")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.AccountsManager)]
    public async Task<IActionResult> RemoveLineItem(Guid id, Guid lineItemId, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => billingService.RemoveLineItemAsync(id, lineItemId, cancellationToken), "Failed to remove line item.");
        return RedirectToAction(nameof(InvoiceDetail), new { id });
    }

    [HttpPost("invoices/{id:guid}/issue")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.AccountsManager)]
    public async Task<IActionResult> IssueInvoice(Guid id, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => billingService.IssueInvoiceAsync(id, cancellationToken),
            "Cannot issue invoice — ensure it has at least one line item.", "Invoice issued.");
        return RedirectToAction(nameof(InvoiceDetail), new { id });
    }

    [HttpPost("invoices/{id:guid}/void")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.AccountsManager)]
    public async Task<IActionResult> VoidInvoice(Guid id, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => billingService.VoidInvoiceAsync(id, cancellationToken),
            "Failed to void invoice.", "Invoice voided.");
        return RedirectToAction(nameof(InvoiceDetail), new { id });
    }

    [HttpPost("invoices/{id:guid}/payments")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.AccountsManager)]
    public async Task<IActionResult> RecordPayment(Guid id, [FromForm] decimal amount, [FromForm] string method,
        [FromForm] Guid recordedByUserId, [FromForm] string? referenceNumber, [FromForm] string? notes, CancellationToken cancellationToken)
    {
        var request = new RecordPaymentRequest(id, amount, method, recordedByUserId, referenceNumber, notes);
        await RunWithToastAsync(() => billingService.RecordPaymentAsync(request, cancellationToken),
            "Failed to record payment.", "Payment recorded.");
        return RedirectToAction(nameof(InvoiceDetail), new { id });
    }

    // ── Charge Items ─────────────────────────────────────────────────────────

    [HttpGet("charge-items")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.AccountsManager)]
    public async Task<IActionResult> ChargeItems(CancellationToken cancellationToken)
    {
        var items = await billingService.GetAllChargeItemsAsync(cancellationToken: cancellationToken);
        ViewData["Title"] = "Charge Items";
        ViewData["ActivePage"] = "Billing";
        return View(items);
    }

    [HttpGet("charge-items/create")]
    [RoleBasedAuth(UserRoles.Admin)]
    public IActionResult CreateChargeItem()
    {
        ViewData["Title"] = "New Charge Item";
        ViewData["ActivePage"] = "Billing";
        return View();
    }

    [HttpPost("charge-items/create")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> CreateChargeItem(CreateChargeItemRequest request, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => billingService.CreateChargeItemAsync(request, cancellationToken), "Failed to create charge item.");
        return RedirectToAction(nameof(ChargeItems));
    }

    [HttpPost("charge-items/{id:guid}/toggle")]
    [RoleBasedAuth(UserRoles.Admin)]
    public async Task<IActionResult> ToggleChargeItem(Guid id, CancellationToken cancellationToken)
    {
        await RunWithToastAsync(() => billingService.ToggleChargeItemActiveAsync(id, cancellationToken), "Failed to update charge item.");
        return RedirectToAction(nameof(ChargeItems));
    }

    // ── Insurance claims ─────────────────────────────────────────────────────

    [HttpPost("invoices/{id:guid}/claims")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.AccountsManager)]
    public async Task<IActionResult> FileClaim(Guid id, Guid patientInsuranceId, string? claimNumber, CancellationToken cancellationToken)
    {
        if (patientInsuranceId == Guid.Empty || string.IsNullOrWhiteSpace(claimNumber))
        {
            TempData["Error"] = "Choose a policy and enter the insurer's claim number.";
            return RedirectToAction("InvoiceDetail", new { id });
        }

        await RunWithToastAsync(
            () => insuranceService.CreateClaimAsync(new CreateInsuranceClaimRequest(id, patientInsuranceId, claimNumber.Trim()), cancellationToken),
            "Failed to file claim.", "Claim filed.");

        return RedirectToAction("InvoiceDetail", new { id });
    }

    [HttpPost("invoices/{id:guid}/claims/{claimId:guid}/status")]
    [RoleBasedAuth(UserRoles.Admin, UserRoles.AccountsManager)]
    public async Task<IActionResult> UpdateClaimStatus(Guid id, Guid claimId, string status,
        decimal? approvedAmount, string? rejectionReason, CancellationToken cancellationToken)
    {
        // Only send the field that matters for the chosen status.
        var amount = status is "Approved" or "Paid" ? approvedAmount : null;
        var reason = status == "Rejected" && !string.IsNullOrWhiteSpace(rejectionReason) ? rejectionReason.Trim() : null;

        await RunWithToastAsync(
            () => insuranceService.UpdateClaimStatusAsync(claimId, new UpdateClaimStatusRequest(status, amount, reason), cancellationToken),
            "Failed to update claim.", $"Claim marked {status.ToLowerInvariant()}.");

        return RedirectToAction("InvoiceDetail", new { id });
    }
}
