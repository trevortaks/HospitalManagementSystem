using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.UnitTests;

/// <summary>Patients pay in another currency at the rate of the day, while the books stay in the hospital's own.</summary>
public sealed class PaymentCurrencyTests : IntegrationTestBase
{
    private sealed record Person(Guid Id, string Role) : ICurrentUser;

    private readonly HospitalClock _clock = new();
    private readonly Person _boss = new(Guid.NewGuid(), UserRoles.Admin);
    private readonly Person _ann = new(Guid.NewGuid(), UserRoles.AccountsManager);
    private readonly Patient _patient = TestFixtures.CreatePatient();

    protected override async Task SeedAsync(HospitalMS.Data.Persistence.HospitalDbContext context)
    {
        context.AddRange(_patient, TestFixtures.CreateUser(id: _boss.Id, role: _boss.Role), TestFixtures.CreateUser(id: _ann.Id, role: _ann.Role),
            new HospitalProfile { Id = 1, Name = "Clinic", Currency = "USD" });
        await context.SaveChangesAsync();
    }

    private BillingService Billing => new(CreateContext(), _clock);
    private RefundService Refunds(Person who) => new(CreateContext(), who, _clock);
    private CashierService Cashier(Person who) => new(CreateContext(), who, _clock);
    private ExchangeRateService Rates => new(CreateContext(), _ann, _clock);

    private async Task<Guid> InvoiceAsync(decimal total)
    {
        var invoice = TestFixtures.CreateInvoice(patientId: _patient.Id, createdByUserId: _ann.Id, status: InvoiceStatus.Issued, totalAmount: total);
        invoice.ProfileId = 1;
        Context.Add(invoice);
        await Context.SaveChangesAsync();
        return invoice.Id;
    }

    private Task<InvoiceResponse> PayAsync(Guid invoice, decimal amount, string? currency = "ZWG", string method = PaymentMethod.Cash, decimal? rate = null) =>
        Billing.RecordPaymentAsync(new(invoice, amount, method, _ann.Id, Currency: currency, ExchangeRate: rate));

    private async Task<RefundResponse> RefundAsync(Guid payment, decimal amount, string kind = RefundKind.Refund)
    {
        var asked = await Refunds(_ann).RequestAsync(new(Guid.NewGuid(), payment, kind, amount, "A reason"));
        return await Refunds(_boss).ApproveAsync(asked.Id, null);
    }

    [Theory]
    [InlineData(80, 25.4, 2032, 80)]        // all of it
    [InlineData(80, 25.4, 1000, 39.37)]     // a part
    [InlineData(10.01, 27.123456, 271.51, 10.01)] // rounded up to settle
    [InlineData(100, 0.0394, 3.94, 100)]    // the hospital's currency is the smaller one
    [InlineData(100.10, 0.0394, 3.95, 100.10)] // one cent of the other is worth more than what was open
    public void WhatIsHandedOver_PaysTheRightPart(decimal balance, decimal rate, decimal handed, decimal pays)
    {
        Assert.Equal(pays, Conversion.Pays(handed, rate, balance));
        Assert.Equal(balance, Conversion.Pays(Conversion.ToSettle(balance, rate), rate, balance));
    }

    [Fact]
    public async Task APayment_NeedsTheRateOfToday_AndKeepsIt()
    {
        var invoice = await InvoiceAsync(80);
        Assert.Contains("no exchange rate for ZWG today", (await Assert.ThrowsAsync<InvalidOperationException>(() => PayAsync(invoice, 100))).Message);
        Context.Add(new ExchangeRate { BaseCurrency = "USD", Currency = "ZWG", Rate = 20, Day = _clock.Today.AddDays(-1), SetAtUtc = _clock.UtcNow, SetByUserId = _ann.Id });
        Context.Add(new ExchangeRate { BaseCurrency = "ZAR", Currency = "ZWG", Rate = 2, Day = _clock.Today, SetAtUtc = _clock.UtcNow, SetByUserId = _ann.Id });
        await Context.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => PayAsync(invoice, 100)); // yesterday's, and that of another currency

        await Rates.SetAsync(new("ZWG", 25));
        var paid = await PayAsync(invoice, 1000, rate: 25);
        Assert.Equal((40m, 40m, InvoiceStatus.PartiallyPaid), (paid.PaidAmount, paid.BalanceDue, paid.Status));

        // The rate changes while the page is open: nothing is recorded at a rate that nobody saw.
        await Rates.SetAsync(new("ZWG", 26));
        Assert.Contains("changed to 26", (await Assert.ThrowsAsync<InvalidOperationException>(() => PayAsync(invoice, 1000, rate: 25))).Message);
        Assert.Contains("ZWG\u00a01,040.00 (USD\u00a040.00)", (await Assert.ThrowsAsync<InvalidOperationException>(() => PayAsync(invoice, 1040.01m))).Message);
        await Assert.ThrowsAsync<ArgumentException>(() => PayAsync(invoice, 0.01m));
        paid = await PayAsync(invoice, 1040, rate: 26);
        Assert.Equal((0m, InvoiceStatus.Paid), (paid.BalanceDue, paid.Status));

        var first = paid.Payments.Single(p => p.ExchangeRate == 25);
        Assert.Equal((40m, "ZWG", 1000m), (first.Amount, first.Currency, first.CurrencyAmount));
        var receipt = (await Billing.GetReceiptAsync(invoice, first.Id))!;
        Assert.Equal(("ZWG", 1000m, 25m, 40m), (receipt.Currency, receipt.CurrencyAmount, receipt.ExchangeRate, receipt.BalanceAfter));
    }

    [Fact]
    public async Task TheHospitalsOwnCurrency_IsAnOrdinaryPayment()
    {
        var payment = (await PayAsync(await InvoiceAsync(80), 30, "USD")).Payments.Single();
        Assert.Equal((30m, null, null, null), (payment.Amount, payment.Currency, payment.CurrencyAmount, payment.ExchangeRate));
    }

    [Fact]
    public async Task Rates_AreChecked_AndTheLastOneCounts()
    {
        foreach (var (currency, rate) in new (string?, decimal)[] { ("USD", 1), ("XXX", 1), (null, 1), ("ZWG", 0), ("ZWG", -1), ("ZWG", 1.1234567m) })
            await Assert.ThrowsAsync<ArgumentException>(() => Rates.SetAsync(new(currency, rate)));
        await Rates.SetAsync(new("ZWG", 25));
        await Rates.SetAsync(new("ZAR", 18.5m));
        var rates = await Rates.SetAsync(new("ZWG", 25.5m));
        Assert.Equal([("ZAR", 18.5m, true), ("ZWG", 25.5m, true)], rates.Latest.Select(r => (r.Currency, r.Rate, r.IsToday)));
        Assert.Equal(3, rates.History.Count);
    }

    [Fact]
    public async Task Refunds_GoByTheRateOfThePayment_AndAddUpToWhatWasHandedOver()
    {
        await Rates.SetAsync(new("ZWG", 25.4321m));
        var payment = (await PayAsync(await InvoiceAsync(100), 1000)).Payments.Single(); // USD 39.32
        await Rates.SetAsync(new("ZWG", 60));

        var parts = new List<decimal>();
        foreach (var amount in new[] { 13.11m, 13.11m, 13.10m }) parts.Add((await RefundAsync(payment.Id, amount)).CurrencyAmount!.Value);
        Assert.Equal(39.32m, payment.Amount);
        Assert.Equal(1000, parts.Sum());
        Assert.All(parts, p => Assert.InRange(p, 333, 334));

        // One that failed can be given back again, all of it.
        var last = await Context.Refunds.AsNoTracking().OrderByDescending(r => r.RequestedAtUtc).FirstAsync();
        await Refunds(_boss).CloseAsync(last.Id, new(true, Note: "Nobody came"));
        Assert.Equal(last.CurrencyAmount, (await RefundAsync(payment.Id, last.Amount)).CurrencyAmount);
    }

    [Fact]
    public async Task ADrawer_CountsEachCurrencyForItself()
    {
        await Rates.SetAsync(new("ZWG", 25));
        await Assert.ThrowsAsync<ArgumentException>(() => Cashier(_ann).OpenAsync(new(10, new() { ["ZWG"] = -1 })));
        await Assert.ThrowsAsync<ArgumentException>(() => Cashier(_ann).OpenAsync(new(10, new() { ["USD"] = 1 })));
        var shift = (await Cashier(_ann).OpenAsync(new(10, new() { ["ZWG"] = 100 }))).Shift.Id;
        var invoice = await InvoiceAsync(100);
        await PayAsync(invoice, 20, "USD");
        await PayAsync(invoice, 500);
        var wrong = (await PayAsync(invoice, 250)).Payments.Single(p => p.CurrencyAmount == 250);
        await PayAsync(invoice, 125, method: PaymentMethod.MobileMoney); // never in the drawer
        await RefundAsync(wrong.Id, wrong.Amount, RefundKind.Reversal);

        var open = (await Cashier(_ann).GetCurrentAsync())!;
        Assert.Equal(30, open.Shift.ExpectedCash);
        Assert.Equal(new DrawerCash("ZWG", 100, 600, null), open.Shift.Other.Single());

        Assert.Contains("Count the cash in ZWG", (await Assert.ThrowsAsync<InvalidOperationException>(() => Cashier(_ann).CloseAsync(new(shift, 30)))).Message);
        var problem = (await Assert.ThrowsAsync<InvalidOperationException>(() => Cashier(_ann).CloseAsync(new(shift, 30, null, new() { ["ZWG"] = 590 })))).Message;
        Assert.Contains("ZWG\u00a010.00 is missing", problem);
        Assert.DoesNotContain("30.00", problem);
        var closed = await Cashier(_ann).CloseAsync(new(shift, 30, "Wrong change", new() { ["ZWG"] = 590, ["ZAR"] = 0 }));
        Assert.Equal((0m, "Wrong change"), (closed.Shift.Variance, closed.VarianceExplanation));
        Assert.Equal(new DrawerCash("ZWG", 100, 600, 590), closed.Shift.Other.Single());
        Assert.Equal(-10, closed.Shift.Other.Single().Variance);
    }

    [Fact]
    public async Task CashThatGoesBack_LeavesTheDrawerOfItsCurrency_AndTheReportSaysBoth()
    {
        await Rates.SetAsync(new("ZWG", 25));
        var invoice = await InvoiceAsync(100);
        var payment = (await PayAsync(invoice, 1000)).Payments.Single();
        await PayAsync(invoice, 10, "USD");
        var refund = await RefundAsync(payment.Id, 10);
        await Cashier(_boss).OpenAsync(new(50));
        await Refunds(_boss).CloseAsync(refund.Id, new(false, PaymentMethod.Cash));
        var shift = (await Cashier(_boss).GetCurrentAsync())!.Shift;
        Assert.Equal((50m, -250m), (shift.ExpectedCash, shift.Other.Single().Expected));

        var reports = new FinancialReportService(CreateContext(), _clock);
        var report = await reports.GetCollectionsAsync(new(_clock.Today, _clock.Today));
        Assert.Equal(new MethodTotals(PaymentMethod.Cash, 50, 10, 0), report.Methods.Single());
        Assert.Equal(new CurrencyTotals("ZWG", new MethodTotals(PaymentMethod.Cash, 1000, 250, 0)), report.OtherCurrencies.Single());
        Assert.Empty(await reports.CheckAsync());
    }
}
