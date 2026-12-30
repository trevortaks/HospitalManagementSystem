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
            Assert.Contains($"/finance/reports/pdf?name={report}", page);
            Assert.Contains(text, await ReadPdfAsync(ann, $"/finance/reports/pdf?name={report}"));
        }
        Assert.Contains(refund.Number, await ReadPdfAsync(ann, $"{refundUrl}/pdf"));
        Assert.Contains("Seen by mistake", await ReadPdfAsync(ann, $"{creditUrl}/pdf"));
        Assert.Contains("1.00 missing", await ReadPdfAsync(ann, $"/finance/shifts/{shift}/pdf"));
        Assert.Contains("Balance due", await ReadPdfAsync(ann, $"{url}/pdf"));
        foreach (var report in new[] { "/reports/pdf", "/reports/patients/pdf", "/reports/revenue/pdf", "/reports/occupancy/pdf", "/reports/inventory/pdf" })
            Assert.Contains("As of", await ReadPdfAsync(ann, report));
        Assert.Contains("The last day is before the first", await ann.OpenAsync("/finance/reports/pdf?name=revenue&from=2026-02-01&to=2026-01-01"));
        Assert.Equal(HttpStatusCode.NotFound, await ann.StatusAsync("/finance/reports/pdf?name=other"));
        Assert.Contains("The last day is before the first", await ann.OpenAsync("/finance/reports?from=2026-02-01&to=2026-01-01"));
        Assert.Equal(HttpStatusCode.NotFound, await ann.StatusAsync("/finance/reports?name=other"));

        // Doctors see the invoice, and none of the ways to change its money.
        var doctor = await SignInAsync("dr");
        page = await doctor.OpenAsync(url);
        Assert.Contains(refund.Number, page);
        Assert.DoesNotContain("/finance/", page);
        foreach (var hidden in new[] { "/finance/refunds", refundUrl, creditUrl, "/finance/cashier", "/finance/reports", ask })
            Assert.Equal(HttpStatusCode.Forbidden, await doctor.StatusAsync(hidden));
        foreach (var hidden in new[] { $"{refundUrl}/pdf", $"{creditUrl}/pdf", $"/finance/shifts/{shift}/pdf", "/finance/reports/pdf", "/reports/revenue/pdf" })
            Assert.Equal(HttpStatusCode.Forbidden, await doctor.StatusAsync(hidden));
        Assert.DoesNotContain("Collected by month", await ReadPdfAsync(doctor, "/reports/pdf"));
        Assert.Equal(HttpStatusCode.Forbidden, await ann.StatusAsync(rules));
    }

    [PostgresFact]
    public async Task APatientPaysInAnotherCurrency_AtTheRateOfTheDay()
    {
        var record = await AddAsync(TestFixtures.CreatePatient());
        var ann = await AddStaffAsync("ann", UserRoles.AccountsManager);
        var admin = await AddStaffAsync("boss", UserRoles.Admin);
        await AddStaffAsync("dr", UserRoles.Doctor);
        var cashier = await SignInAsync("ann");
        const string rates = "/finance/exchange-rates";
        Assert.Contains("currency is not chosen yet", await cashier.OpenAsync(rates));
        var profile = await AddAsync(new HospitalProfile { Name = "Clinic", Currency = "USD", CreatedByUserId = admin.Id });
        var invoice = TestFixtures.CreateInvoice(patientId: record.Id, createdByUserId: ann.Id, status: InvoiceStatus.Issued, totalAmount: 80);
        invoice.ProfileId = profile.Id;
        await AddAsync(invoice);
        var url = $"/billing/invoices/{invoice.Id}";

        Assert.DoesNotContain("name=\"currency\"", await cashier.OpenAsync(url));
        Assert.Contains("own currency", await cashier.SubmitAsync(rates, rates, ("Currency", "USD"), ("Rate", "1")));
        Assert.Contains("1 USD = 25.4 ZWG", await cashier.SubmitAsync(rates, rates, ("Currency", "ZWG"), ("Rate", "25.4")));
        var page = await cashier.SubmitAsync("/finance/cashier", "/finance/cashier/open", ("OpeningCash", "20"), ("Other[ZWG]", "100"));
        Assert.Contains("Your shift is open", page);
        Assert.Contains("Cash in ZWG", page);

        page = (await cashier.OpenAsync(url)).Replace('\u00a0', ' ').Replace("&#xA0;", " ").Replace("&nbsp;", " ");
        Assert.Contains("ZWG 2,032.00", page);
        Assert.Contains("value=\"ZWG 25.4\"", page);
        page = await cashier.SubmitAsync(url, $"{url}/payments", ("amount", "1016"), ("currency", "ZWG 25.4"), ("method", "Cash"));
        Assert.Contains("Payment recorded.", page);
        Assert.Contains("1,016.00 at 25.4", page);
        Payment payment;
        await using (var context = CreateContext()) payment = await context.Payments.SingleAsync();
        Assert.Equal((40m, "ZWG", 1016m, 25.4m), (payment.Amount, payment.Currency, payment.CurrencyAmount, payment.ExchangeRate));
        Assert.Contains("Rate for 1 USD", await cashier.OpenAsync($"{url}/payments/{payment.Id}/receipt"));

        var ask = $"/finance/refunds/new?invoiceId={invoice.Id}&paymentId={payment.Id}";
        page = await cashier.OpenAsync(ask);
        Assert.Contains("goes back in ZWG", page);
        await cashier.SubmitAsync(ask, "/finance/refunds/new",
            ("invoiceId", invoice.Id.ToString()), ("PaymentId", payment.Id.ToString()), ("Kind", "Refund"), ("Id", Field(page, "Id")), ("Amount", "10"), ("Reason", "Paid too much"));
        Refund refund;
        await using (var context = CreateContext()) refund = await context.Refunds.SingleAsync();
        Assert.Equal(254, refund.CurrencyAmount);
        var refundUrl = $"/finance/refunds/{refund.Id}";
        var boss = await SignInAsync("boss");
        Assert.Contains("254.00", await boss.SubmitAsync(refundUrl, $"{refundUrl}/approve"));

        Guid shift;
        await using (var context = CreateContext()) shift = await context.CashierShifts.Select(s => s.Id).SingleAsync();
        page = await cashier.SubmitAsync("/finance/cashier", "/finance/cashier/close", ("ShiftId", shift.ToString()), ("CountedCash", "20"), ("Other[ZWG]", "1100"));
        Assert.Contains("16.00 is missing", page);
        Assert.Contains("value=\"1100.00\"", page);
        page = await cashier.SubmitAsync("/finance/cashier", "/finance/cashier/close", ("ShiftId", shift.ToString()), ("CountedCash", "20"), ("Other[ZWG]", "1116"));
        Assert.Contains("Cashier report", page);
        Assert.Contains("Of this, in other currencies", await cashier.OpenAsync("/finance/reports?name=collections"));
        Assert.Contains("Missing in ZWG", await cashier.OpenAsync("/finance/reports?name=shifts"));

        var doctor = await SignInAsync("dr");
        Assert.DoesNotContain("name=\"currency\"", await doctor.OpenAsync(url));
        Assert.Equal(HttpStatusCode.Forbidden, await doctor.StatusAsync(rates));
    }
}
