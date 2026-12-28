using System.Net;
using System.Text.RegularExpressions;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>A cashier's day, a refund, a credit note and the reports, through the pages.</summary>
public sealed class FinanceWorkflowTests() : WebWorkflow("Africa/Harare")
{
    private static string Field(string page, string name) =>
        Regex.Match(page, $"name=\"{name}\"[^>]*value=\"([^\"]*)\"") is { Success: true } m ? m.Groups[1].Value : throw new InvalidOperationException($"No field {name}.");

    [PostgresFact]
    public async Task FromAnOpenDrawer_ToRefund_CreditNote_AndReports()
    {
        var record = await AddAsync(TestFixtures.CreatePatient(firstName: "Jane"));
        var cashier = await AddStaffAsync("ann", UserRoles.AccountsManager);
        await AddStaffAsync("ben", UserRoles.AccountsManager);
        await AddStaffAsync("boss", UserRoles.Admin);
        await AddStaffAsync("dr", UserRoles.Doctor);
        var item = await AddAsync(TestFixtures.CreateChargeItem(code: "CONS", description: "Consultation", unitPrice: 80));
        var invoice = TestFixtures.CreateInvoice(patientId: record.Id, createdByUserId: cashier.Id, totalAmount: 80);
        invoice.SubtotalAmount = 80;
        await AddAsync(invoice);
        var line = await AddAsync(new InvoiceLineItem { InvoiceId = invoice.Id, ChargeItemId = item.Id, Description = "Consultation", UnitPrice = 80, TotalPrice = 80 });
        var url = $"/billing/invoices/{invoice.Id}";

        // The hospital chooses its methods; a wrong entry keeps what was typed.
        var boss = await SignInAsync("boss");
        const string rules = "/finance/rules";
        var previous = Regex.Match(await boss.OpenAsync(rules), "name=\"previous\" value=\"(.*?)\" />").Groups[1].Value; // JSON, so with quotes
        Assert.Contains("numbers of days that go up", await boss.SubmitAsync(rules, rules, ("previous", previous), ("DebtDays", "60, 30"), ("PaymentMethods", "cash\nEcoCash")));
        Assert.Contains("rules for money are saved", await boss.SubmitAsync(rules, rules,
            ("previous", previous), ("DebtDays", "30, 60"), ("PaymentMethods", "cash\r\nEcoCash"), ("CashNeedsShift", "true")));
        Assert.Contains("Someone else changed", await boss.SubmitAsync(rules, rules, ("previous", previous), ("DebtDays", "30"), ("PaymentMethods", "Cash")));

        var ann = await SignInAsync("ann");
        Assert.Contains("Invoice issued.", await ann.SubmitAsync(url, $"{url}/issue"));
        Assert.Contains("Open your cashier shift first", await ann.SubmitAsync(url, $"{url}/payments", ("amount", "80"), ("method", "Cash")));
        Assert.Contains("Your shift is open", await ann.SubmitAsync("/finance/cashier", "/finance/cashier/open", ("openingCash", "20")));
        Assert.Contains("Choose a payment method", await ann.SubmitAsync(url, $"{url}/payments", ("amount", "80"), ("method", "Card")));
        var page = await ann.SubmitAsync(url, $"{url}/payments", ("amount", "80"), ("method", "Cash"));
        Assert.Contains("Payment recorded.", page);
        var unpaid = await AddAsync(TestFixtures.CreateInvoice(patientId: record.Id, createdByUserId: cashier.Id, status: InvoiceStatus.Issued, totalAmount: 5));
        Assert.Contains(">EcoCash<", await ann.OpenAsync($"/billing/invoices/{unpaid.Id}")); // as the hospital wrote it
        Assert.DoesNotContain("data-confirm=\"Void this invoice?\"", page);
        Payment payment;
        await using (var context = CreateContext()) payment = await context.Payments.SingleAsync();

        // Ann asks; the form that is sent twice asks once; she cannot approve it.
        var ask = $"/finance/refunds/new?invoiceId={invoice.Id}&paymentId={payment.Id}";
        page = await ann.OpenAsync(ask);
        (string, string)[] entry = [("invoiceId", invoice.Id.ToString()), ("PaymentId", payment.Id.ToString()), ("Kind", "Refund"), ("Id", Field(page, "Id"))];
        page = await ann.SubmitAsync(ask, "/finance/refunds/new", [.. entry, ("Amount", "90"), ("Reason", "Paid twice at the desk")]);
        Assert.Contains("Only 80.00 of this payment", page);
        Assert.Contains("Paid twice at the desk", page);
        for (var i = 0; i < 2; i++)
            page = await ann.SubmitAsync(ask, "/finance/refunds/new", [.. entry, ("Amount", "30"), ("Reason", "Paid twice at the desk")]);
        Assert.Contains("Withdraw my request", page);
        Assert.DoesNotContain(">Approve<", page);
        Refund refund;
        await using (var context = CreateContext()) refund = await context.Refunds.SingleAsync();
        var refundUrl = $"/finance/refunds/{refund.Id}";
        Assert.Contains("Only an administrator can approve this", await ann.SubmitAsync(refundUrl, $"{refundUrl}/approve"));
        Assert.Contains("Refunds and credit notes to approve", await boss.OpenAsync("/attention"));
        Assert.Contains("Waits for your decision", await boss.OpenAsync("/finance/refunds?status=Requested"));
        Assert.Contains("Not confirmed as given back yet", await boss.SubmitAsync(refundUrl, $"{refundUrl}/approve"));

        // Ben gives the cash back from his drawer.
        var ben = await SignInAsync("ben");
        Assert.Contains("Refunds to give back", await ben.OpenAsync("/attention"));
        Assert.Contains("someone else has to give the cash back", await ann.SubmitAsync(refundUrl, $"{refundUrl}/close", ("Failed", "false"), ("Method", "Cash")));
        await ben.SubmitAsync("/finance/cashier", "/finance/cashier/open", ("openingCash", "50"));
        page = await ben.SubmitAsync(refundUrl, $"{refundUrl}/close", ("Failed", "false"), ("Method", "Cash"));
        Assert.Contains("Given back by", page);
        Assert.Contains("Refund receipt", page);

        // The rest of the consultation is credited.
        var credit = $"/finance/credit-notes/new?invoiceId={invoice.Id}";
        page = await ann.OpenAsync(credit);
        (string, string)[] note = [("invoiceId", invoice.Id.ToString()), ("id", Field(page, "id")), ("lineIds", line.Id.ToString()), ("reason", "Seen by mistake")];
        page = await ann.SubmitAsync(credit, "/finance/credit-notes/new", [.. note, ("cause", "CancelledService"), ("amounts", "80.01")]);
        Assert.Contains("Only 80.00 can still be credited", page);
        Assert.Contains("value=\"80.01\"", page);
        page = await ann.SubmitAsync(credit, "/finance/credit-notes/new", [.. note, ("cause", "CancelledService"), ("amounts", "30")]);
        Assert.Contains("Not approved yet", page);
        var creditUrl = "/finance/credit-notes/" + Field(page.Replace("/finance/credit-notes/", "name=\"at\" value=\""), "at").Split('/')[0];
        Assert.Contains("Cancelled service: Seen by mistake", await boss.SubmitAsync(creditUrl, $"{creditUrl}/approve"));
        page = await ann.OpenAsync(url);
        Assert.Contains("Credited: 30.00", page);
        Assert.Contains(">Paid<", page); // 80 − 30 credited − 50 kept

        // Closing: a difference needs an explanation, and Ann's count is reviewed by someone else.
        Guid shift;
        await using (var context = CreateContext()) shift = await context.CashierShifts.Where(s => s.UserId == cashier.Id).Select(s => s.Id).SingleAsync();
        page = await ann.SubmitAsync("/finance/cashier", "/finance/cashier/close", ("ShiftId", shift.ToString()), ("CountedCash", "99"));
        Assert.Contains("1.00 is missing", page);
        Assert.Contains("value=\"99.00\"", page);
        page = await ann.SubmitAsync("/finance/cashier", "/finance/cashier/close", ("ShiftId", shift.ToString()), ("CountedCash", "99"), ("Explanation", "Wrong change"));
        Assert.Contains("Cashier report", page);
        Assert.Contains("1.00 missing", page);
        Assert.DoesNotContain("I have checked this shift", page);
        Assert.Contains("Reviewed by", await ben.SubmitAsync($"/finance/shifts/{shift}", $"/finance/shifts/{shift}/review", ("note", "Counted again")));

        foreach (var (report, text) in new[] { ("collections", "50.00"), ("revenue", "CONS Consultation"), ("balances", "0–30 days"), ("corrections", "Seen by mistake"), ("shifts", "Missing in counted drawers") })
        {
            page = await ann.OpenAsync($"/finance/reports?name={report}");
            Assert.Contains(text, page);
            Assert.DoesNotContain("do not agree", page);
        }
        Assert.Contains("The last day is before the first", await ann.OpenAsync("/finance/reports?from=2026-02-01&to=2026-01-01"));
        Assert.Equal(HttpStatusCode.NotFound, await ann.StatusAsync("/finance/reports?name=other"));

        // Doctors see the invoice, and none of the ways to change its money.
        var doctor = await SignInAsync("dr");
        page = await doctor.OpenAsync(url);
        Assert.Contains(refund.Number, page);
        Assert.DoesNotContain("/finance/", page);
        foreach (var hidden in new[] { "/finance/refunds", refundUrl, creditUrl, "/finance/cashier", "/finance/reports", ask })
            Assert.Equal(HttpStatusCode.Forbidden, await doctor.StatusAsync(hidden));
        Assert.Equal(HttpStatusCode.Forbidden, await ann.StatusAsync(rules));
    }
}
