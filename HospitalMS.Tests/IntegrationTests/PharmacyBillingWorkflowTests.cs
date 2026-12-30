using System.Net;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>From a prescription and a lab order through the pharmacy to a printed receipt, through the pages.</summary>
public sealed class PharmacyBillingWorkflowTests() : WebWorkflow("Africa/Harare")
{
    [PostgresFact]
    public async Task FromPriceAndDelivery_ToDispensing_Invoice_AndReceipt()
    {
        var record = await AddAsync(TestFixtures.CreatePatient(firstName: "Jane"));
        var doctor = await AddStaffAsync("dr.banda", UserRoles.Doctor);
        var pharmacist = await AddStaffAsync("pharm", UserRoles.Pharmacist);
        var accountant = await AddStaffAsync("accounts", UserRoles.AccountsManager);
        await AddStaffAsync("boss", UserRoles.Admin);
        var medication = await AddAsync(TestFixtures.CreateMedication());
        await AddAsync(TestFixtures.CreateMedication(genericName: "Zinc", brandName: null, strength: null));
        var category = await AddAsync(TestFixtures.CreateInventoryCategory());
        var item = await AddAsync(TestFixtures.CreateInventoryItem(categoryId: category.Id, currentStock: 5));
        await AddAsync(TestFixtures.CreateChargeItem(code: "PILL", description: "Medicine", unitPrice: 0.5m));
        var encounter = await AddAsync(TestFixtures.CreateEncounter(patientId: record.Id, attendingDoctorId: doctor.Id));
        var prescription = await AddAsync(TestFixtures.CreatePrescription(encounterId: encounter.Id, patientId: record.Id, prescribedByUserId: doctor.Id, medicationId: medication.Id));

        // The Admin prices the medication; the row of the other one is sent along empty.
        var boss = await SignInAsync("boss");
        const string prices = "/billing/automatic-charges?source=Medication";
        Assert.Contains("Zinc", await boss.OpenAsync(prices));
        var page = await boss.SubmitAsync(prices, "/billing/automatic-charges", ("source", "Medication"), ("page", "1"),
            ("keys", Guid.NewGuid().ToString()), ("previous", ""), ("codes", ""),
            ("keys", medication.Id.ToString()), ("previous", ""), ("codes", "pill"));
        Assert.Contains("Prices saved.", page);

        // The pharmacy links the stock item and receives a batch, under its own name whatever the form says.
        var pharmacy = await SignInAsync("pharm");
        page = await pharmacy.SubmitAsync($"/medications/{medication.Id}/stock", $"/medications/{medication.Id}/stock", ("inventoryItemId", item.Id.ToString()));
        Assert.Contains("now takes from stock", page);
        page = await pharmacy.SubmitAsync($"/inventory/items/{item.Id}", $"/inventory/items/{item.Id}/stock-in",
            ("quantity", "20"), ("batchNumber", "B-77"), ("expiryDate", "2099-12-31"), ("PerformedByUserId", doctor.Id.ToString()));
        Assert.Contains("Stock received.", page);
        Assert.Contains("B-77", page);

        // More than there is: the form comes back with what was entered, asks for a reason, and then goes on.
        var dispense = $"/prescriptions/{prescription.Id}/dispense";
        Assert.Contains("25 Tablet", await pharmacy.OpenAsync(dispense));
        page = await pharmacy.SubmitAsync(dispense, dispense, ("quantityDispensed", "30"));
        Assert.Contains("5 too few", page);
        Assert.Contains("value=\"30\"", page);
        page = await pharmacy.SubmitAsync(dispense, dispense, ("quantityDispensed", "30"), ("shortageReason", "Delivery of this morning"));
        Assert.Contains("Prescription dispensed.", page);
        Assert.Contains("nothing to dispense", await pharmacy.OpenAsync(dispense));
        Assert.Contains("Delivery of this morning", await pharmacy.OpenAsync("/inventory/checks"));
        await using (var context = CreateContext())
        {
            Assert.Equal(-5, (await context.InventoryItems.SingleAsync()).CurrentStock);
            Assert.All(await context.StockTransactions.ToListAsync(), t => Assert.Equal(pharmacist.Id, t.PerformedByUserId));
        }

        // Accounts find the draft, issue it and take a part payment, for which there is a receipt.
        var accounts = await SignInAsync("accounts");
        Invoice draft;
        await using (var context = CreateContext()) draft = await context.Invoices.SingleAsync();
        Assert.Equal((InvoiceStatus.Draft, 15m), (draft.Status, draft.TotalAmount));
        var invoice = $"/billing/invoices/{draft.Id}";
        page = await accounts.OpenAsync(invoice);
        Assert.Contains("Medicine: Amoxicillin 500 mg", page);
        Assert.Contains("added automatically", page);
        Assert.Contains("Invoice issued.", await accounts.SubmitAsync(invoice, $"{invoice}/issue"));
        Assert.Contains("Only 15.00 is still to be paid", await accounts.SubmitAsync(invoice, $"{invoice}/payments", ("amount", "20"), ("method", "Cash")));
        Assert.Contains("Payment recorded.", await accounts.SubmitAsync(invoice, $"{invoice}/payments",
            ("amount", "10"), ("method", "Cash"), ("recordedByUserId", doctor.Id.ToString())));
        Payment payment;
        await using (var context = CreateContext()) payment = await context.Payments.SingleAsync();
        Assert.Equal(accountant.Id, payment.RecordedByUserId);
        Assert.Contains("Payment receipt", await ReadPdfAsync(accounts, $"{invoice}/payments/{payment.Id}/receipt/pdf"));
        page = await accounts.OpenAsync($"{invoice}/payments/{payment.Id}/receipt");
        Assert.Contains($"/payments/{payment.Id}/receipt/pdf", page);
        Assert.Contains("RCT-", page);
        Assert.Contains("Jane", page);
        Assert.Contains(">5.00<", page); // still to be paid

        // Each page only for its roles.
        var doctorsPages = await SignInAsync("dr.banda");
        foreach (var (browser, url) in new[]
        {
            (pharmacy, prices), (pharmacy, "/billing/unbilled"), (accounts, "/inventory/checks"), (accounts, dispense),
            (doctorsPages, dispense), (doctorsPages, $"/medications/{medication.Id}/stock"), (doctorsPages, prices)
        })
            Assert.Equal(HttpStatusCode.Forbidden, await browser.StatusAsync(url));
        Assert.Equal(HttpStatusCode.Forbidden, await accounts.SubmitStatusAsync(prices, "/billing/automatic-charges", ("source", "Medication")));
    }

    [PostgresFact]
    public async Task ADelivery_KeepsTheBatchOfEachLine_EvenWhenTheFirstHasNone()
    {
        var pharmacist = await AddStaffAsync("pharm", UserRoles.Pharmacist);
        var category = await AddAsync(TestFixtures.CreateInventoryCategory());
        var supplier = await AddAsync(new Supplier { Name = "Pharma Ltd" });
        var order = await AddAsync(new PurchaseOrder { SupplierId = supplier.Id, OrderedByUserId = pharmacist.Id, OrderNumber = "PO-1", Status = PurchaseOrderStatus.Approved });
        var lines = new List<PurchaseOrderLine>();
        foreach (var code in new[] { "A", "B" })
        {
            var item = await AddAsync(TestFixtures.CreateInventoryItem(categoryId: category.Id, code: code, currentStock: 0));
            lines.Add(await AddAsync(new PurchaseOrderLine { PurchaseOrderId = order.Id, InventoryItemId = item.Id, Description = code, QuantityOrdered = 10, UnitCost = 1, TotalCost = 10 }));
        }

        var pharmacy = await SignInAsync("pharm");
        var page = await pharmacy.SubmitAsync($"/supply-chain/purchase-orders/{order.Id}", $"/supply-chain/purchase-orders/{order.Id}/receive",
            ("LineIds", lines[0].Id.ToString()), ("LineQuantities", "10"), ("BatchNumbers", ""), ("ExpiryDates", ""),
            ("LineIds", lines[1].Id.ToString()), ("LineQuantities", "4"), ("BatchNumbers", "B-1"), ("ExpiryDates", "2099-01-31"));

        Assert.Contains("Delivery received into stock.", page);
        await using var context = CreateContext();
        var batch = await context.StockBatches.SingleAsync();
        Assert.Equal((lines[1].InventoryItemId, "B-1", 4, new DateOnly(2099, 1, 31)), (batch.ItemId, batch.BatchNumber, batch.Quantity, batch.ExpiryDate!.Value));
        Assert.Equal([4, 10], await context.InventoryItems.OrderBy(i => i.CurrentStock).Select(i => i.CurrentStock).ToListAsync());
    }
}
