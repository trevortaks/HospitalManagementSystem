using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Extensions;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>Money on PostgreSQL: nothing counts twice, nothing is rewritten, and every report adds up to its records.</summary>
public sealed class PostgresFinanceTests : IAsyncLifetime
{
    private sealed record Person(Guid Id, string Role) : ICurrentUser;

    private readonly HospitalClock _clock = new();
    private readonly PostgresDatabase _database = new();
    private readonly Person _boss = new(Guid.NewGuid(), UserRoles.Admin);
    private readonly Person _ann = new(Guid.NewGuid(), UserRoles.AccountsManager);
    private readonly Person _ben = new(Guid.NewGuid(), UserRoles.AccountsManager);
    private readonly User _doctor = TestFixtures.CreateUser(role: UserRoles.Doctor);
    private readonly Patient _patient = TestFixtures.CreatePatient();
    private readonly ChargeItem _visit = TestFixtures.CreateChargeItem(code: "VISIT", description: "Visit", unitPrice: 100);
    private readonly ChargeItem _test = TestFixtures.CreateChargeItem(code: "TEST", description: "Test", unitPrice: 33.33m);

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        if (PostgresDatabase.Server is null) return;
        await using var services = new ServiceCollection().AddLogging().AddScoped(_ => _database.CreateContext()).BuildServiceProvider();
        await services.InitializeHospitalDatabaseAsync();
        await AddAsync([.. new[] { _boss, _ann, _ben }.Select(p => TestFixtures.CreateUser(id: p.Id, role: p.Role)), _doctor, _patient, _visit, _test]);
    }

    public Task DisposeAsync() => _database.DisposeAsync();

    private async Task AddAsync(params object[] entities)
    {
        await using var context = _database.CreateContext();
        context.AddRange(entities);
        await context.SaveChangesAsync();
    }

    private async Task<T> WithAsync<T>(Func<HospitalDbContext, Task<T>> action)
    {
        await using var context = _database.CreateContext();
        return await action(context);
    }

    private Task<T> RefundsAsync<T>(Person who, Func<RefundService, Task<T>> action) => WithAsync(c => action(new RefundService(c, who, _clock)));
    private Task<T> CreditsAsync<T>(Person who, Func<CreditNoteService, Task<T>> action) => WithAsync(c => action(new CreditNoteService(c, who, _clock)));
    private Task<T> CashierAsync<T>(Person who, Func<CashierService, Task<T>> action) => WithAsync(c => action(new CashierService(c, who, _clock)));
    private Task<T> ReportsAsync<T>(Func<FinancialReportService, Task<T>> action) => WithAsync(c => action(new FinancialReportService(c, _clock)));
    private Task SetAsync(string key, string value) => AddAsync(new HospitalSetting { Key = key, Value = value, UpdatedAtUtc = _clock.UtcNow, UpdatedByUserId = _boss.Id });

    private async Task<InvoiceResponse> InvoiceAsync(decimal discount = 0, decimal tax = 0, params (ChargeItem Item, int Quantity)[] lines)
    {
        await using var context = _database.CreateContext();
        var billing = new BillingService(context);
        var invoice = await billing.CreateInvoiceAsync(new CreateInvoiceRequest(_patient.Id, _ann.Id));
        foreach (var (item, quantity) in lines.Length == 0 ? [(_visit, 1)] : lines) await billing.AddLineItemAsync(invoice.Id, new AddLineItemRequest(item.Id, quantity));
        if (discount != 0 || tax != 0) await billing.UpdateInvoiceAsync(invoice.Id, new UpdateInvoiceRequest(discount, tax, null, null));
        return await billing.IssueInvoiceAsync(invoice.Id);
    }

    private Task<InvoiceResponse> PayAsync(Guid invoice, decimal amount, Person who, string method = PaymentMethod.Cash) =>
        WithAsync(c => new BillingService(c).RecordPaymentAsync(new RecordPaymentRequest(invoice, amount, method, who.Id)));

    private Task<InvoiceResponse> GetAsync(Guid invoice) => WithAsync(async c => (await new BillingService(c).GetInvoiceByIdAsync(invoice))!);

    private Task<RefundResponse> AskAsync(Person who, Guid payment, decimal amount, string kind = RefundKind.Refund, Guid? id = null) =>
        RefundsAsync(who, s => s.RequestAsync(new RequestRefundRequest(id ?? Guid.NewGuid(), payment, kind, amount, "A reason")));

    private Task<CreditNoteResponse> AskCreditAsync(Person who, Guid invoice, params (Guid Line, decimal Amount)[] lines) =>
        CreditsAsync(who, s => s.RequestAsync(new RequestCreditNoteRequest(Guid.NewGuid(), invoice, CreditCause.IncorrectCharge, "A reason", [.. lines.Select(l => new CreditLineRequest(l.Line, l.Amount))])));

    private static async Task<(int Done, int Refused)> RaceAsync(int count, Func<int, Task> action)
    {
        var results = await Task.WhenAll(Enumerable.Range(0, count).Select(i => Task.Run(async () =>
        {
            try { await action(i); return true; }
            catch (InvalidOperationException) { return false; }
        })));
        return (results.Count(r => r), results.Count(r => !r));
    }

    private async Task AssertBooksAgreeAsync() => Assert.Empty(await ReportsAsync(r => r.CheckAsync()));

    [PostgresFact]
    public async Task ARefund_ChangesTheBalance_AndLeavesThePaymentAsItWas()
    {
        var invoice = await PayAsync((await InvoiceAsync()).Id, 100, _ann);
        var payment = invoice.Payments.Single();
        var refund = await AskAsync(_ann, payment.Id, 40);
        Assert.Equal((InvoiceStatus.Paid, 100m), ((await GetAsync(invoice.Id)).Status, (await GetAsync(invoice.Id)).PaidAmount)); // only asked for

        refund = await RefundsAsync(_boss, s => s.ApproveAsync(refund.Id, null));
        Assert.Equal((RefundStatus.Approved, null), (refund.Status, refund.ClosedAtUtc)); // nobody said yet that the money went back
        var after = await GetAsync(invoice.Id);
        Assert.Equal((InvoiceStatus.PartiallyPaid, 60m, 40m), (after.Status, after.PaidAmount, after.BalanceDue));
        Assert.Equal((100m, 40m), (after.Payments.Single().Amount, after.Payments.Single().TakenBack));

        // Without a reference nothing shows that a bank transfer was made; Ann took the cash, so Ben gives it back.
        var bank = new CloseRefundRequest(false, PaymentMethod.BankTransfer);
        await Assert.ThrowsAsync<ArgumentException>(() => RefundsAsync(_ben, s => s.CloseAsync(refund.Id, bank)));
        var cash = new CloseRefundRequest(false, PaymentMethod.Cash);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => RefundsAsync(_ann, s => s.CloseAsync(refund.Id, cash)));
        refund = await RefundsAsync(_ben, s => s.CloseAsync(refund.Id, cash));
        Assert.Equal((RefundStatus.Returned, PaymentMethod.Cash), (refund.Status, refund.ReturnMethod));
        await Assert.ThrowsAsync<InvalidOperationException>(() => RefundsAsync(_boss, s => s.CloseAsync(refund.Id, new CloseRefundRequest(true, Note: "x"))));

        // The receipt of the first payment still says what it said; a new one counts the refund.
        await PayAsync(invoice.Id, 15, _ann, PaymentMethod.Card);
        var receipts = await WithAsync(async c =>
        {
            var second = await c.Payments.Where(p => p.Method == PaymentMethod.Card).Select(p => p.Id).SingleAsync();
            var billing = new BillingService(c);
            return ((await billing.GetReceiptAsync(invoice.Id, payment.Id))!, (await billing.GetReceiptAsync(invoice.Id, second))!);
        });
        Assert.Equal((0m, 0m, 40m), (receipts.Item1.PaidBefore, receipts.Item1.BalanceAfter, receipts.Item1.TakenBack));
        Assert.Equal((60m, 25m), (receipts.Item2.PaidBefore, receipts.Item2.BalanceAfter));
        await AssertBooksAgreeAsync();
    }

    [PostgresFact]
    public async Task ARefundThatFails_CountsAsPaidAgain_AndAReversalIsWholeOrNot()
    {
        var invoice = await PayAsync((await InvoiceAsync()).Id, 100, _ann, PaymentMethod.Card);
        var payment = invoice.Payments.Single().Id;
        var refund = await AskAsync(_ann, payment, 100);
        await RefundsAsync(_boss, s => s.ApproveAsync(refund.Id, null));
        Assert.Equal(InvoiceStatus.Issued, (await GetAsync(invoice.Id)).Status);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => RefundsAsync(_ann, s => s.CloseAsync(refund.Id, new CloseRefundRequest(true, Note: "Card closed"))));
        await RefundsAsync(_boss, s => s.CloseAsync(refund.Id, new CloseRefundRequest(true, Note: "Card closed")));
        Assert.Equal((InvoiceStatus.Paid, 100m), ((await GetAsync(invoice.Id)).Status, (await GetAsync(invoice.Id)).PaidAmount));

        await Assert.ThrowsAsync<InvalidOperationException>(() => AskAsync(_ann, payment, 50, RefundKind.Reversal));
        var reversal = await AskAsync(_ann, payment, 100, RefundKind.Reversal);
        await Assert.ThrowsAsync<InvalidOperationException>(() => AskAsync(_ann, payment, 1)); // all of it is spoken for
        reversal = await RefundsAsync(_boss, s => s.ApproveAsync(reversal.Id, null));
        Assert.False(reversal.CanClose); // no money goes back
        await Assert.ThrowsAsync<InvalidOperationException>(() => RefundsAsync(_boss, s => s.CloseAsync(reversal.Id, new CloseRefundRequest(false, PaymentMethod.Cash))));
        Assert.Equal(0, (await GetAsync(invoice.Id)).PaidAmount);
        Assert.Equal([-100m, 100m, -100m], await WithAsync(c => c.PaymentAdjustments.OrderBy(a => a.Id).Select(a => a.Amount).ToListAsync()));
        await AssertBooksAgreeAsync();
    }

    [PostgresFact]
    public async Task Together_NobodyGivesBackMoreThanWasPaid()
    {
        var invoice = await PayAsync((await InvoiceAsync()).Id, 100, _ann, PaymentMethod.Card);
        var payment = invoice.Payments.Single().Id;
        Assert.Equal((3, 9), await RaceAsync(12, _ => AskAsync(_ann, payment, 30)));

        // The same form sent many times is one request.
        var same = Guid.NewGuid();
        Assert.Equal((8, 0), await RaceAsync(8, _ => AskAsync(_ann, payment, 5, id: same)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => AskAsync(_ann, payment, 6, id: same));

        var asked = await WithAsync(c => c.Refunds.Select(r => r.Id).ToListAsync());
        Assert.Equal(4, asked.Count);
        // Each is approved by three people at once, while others pay.
        var results = await Task.WhenAll(
            RaceAsync(12, i => RefundsAsync(_boss, s => s.ApproveAsync(asked[i % 4], null))),
            RaceAsync(4, _ => InvoicePaymentAsync()));
        Assert.Equal((4, 8), results[0]);
        var paidNow = results[1].Done;
        var after = await GetAsync(invoice.Id);
        Assert.Equal(5 + paidNow, after.PaidAmount);
        Assert.Equal(1 + paidNow, after.Payments.Count);
        Assert.Equal((1, 5), await RaceAsync(6, _ => RefundsAsync(_boss, s => s.CloseAsync(same, new CloseRefundRequest(false, PaymentMethod.Card, "R-1")))));
        await AssertBooksAgreeAsync();

        Task InvoicePaymentAsync() => PayAsync(invoice.Id, 1, _ben, PaymentMethod.Card);
    }

    [PostgresFact]
    public async Task WhoMayApprove_FollowsTheRules()
    {
        var invoice = await PayAsync((await InvoiceAsync()).Id, 100, _ann, PaymentMethod.Card);
        var payment = invoice.Payments.Single().Id;
        var small = await AskAsync(_ann, payment, 20);
        var large = await AskAsync(_ann, payment, 20.01m);
        var byBoss = await AskAsync(_boss, payment, 1);

        Task ApproveAsync(Person who, RefundResponse refund) => RefundsAsync(who, s => s.ApproveAsync(refund.Id, null));
        // Without rules only an Admin approves, and not what they asked for.
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => ApproveAsync(_ben, small));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => ApproveAsync(_boss, byBoss));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => RefundsAsync(_ben, s => s.WithdrawAsync(small.Id)));

        await SetAsync(HospitalSetting.ManagerApprovalLimit, "20.00");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => ApproveAsync(_ann, small));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => ApproveAsync(_ben, large));
        await ApproveAsync(_ben, small);
        await Assert.ThrowsAsync<ArgumentException>(() => RefundsAsync(_boss, s => s.DeclineAsync(large.Id, " ")));
        await RefundsAsync(_boss, s => s.DeclineAsync(large.Id, "Not agreed"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ApproveAsync(_boss, large)); // decided is decided

        await SetAsync(HospitalSetting.AllowOwnApproval, "true");
        await ApproveAsync(_boss, byBoss);
        Assert.Equal(79, (await GetAsync(invoice.Id)).PaidAmount);

        foreach (var amount in new[] { 0, -5, 0.001m, 1.005m }) await Assert.ThrowsAsync<ArgumentException>(() => AskAsync(_ann, payment, amount));
    }

    [PostgresFact]
    public async Task ACreditNote_TakesLinesOff_AfterDiscountAndTax_AndNeverMoreThanTheirPart()
    {
        // 100 + 3 × 33.33 = 199.99, less 20, plus 7.35: the lines share 187.34.
        var invoice = await InvoiceAsync(20, 7.35m, (_visit, 1), (_test, 3));
        var creditable = (await CreditsAsync(_ann, s => s.GetCreditableAsync(invoice.Id)))!;
        Assert.Equal(187.34m, creditable.Lines.Sum(l => l.Charged));
        var visit = creditable.Lines.Single(l => l.Code == "VISIT");
        Assert.InRange(visit.Charged, 93.67m, 93.68m);

        await PayAsync(invoice.Id, 100, _ann, PaymentMethod.Card);
        await Assert.ThrowsAsync<InvalidOperationException>(() => AskCreditAsync(_ann, invoice.Id, (visit.LineId, visit.Charged + 0.01m)));
        await Assert.ThrowsAsync<ArgumentException>(() => AskCreditAsync(_ann, invoice.Id, (Guid.NewGuid(), 1)));
        await Assert.ThrowsAsync<ArgumentException>(() => AskCreditAsync(_ann, invoice.Id));
        Assert.Equal((1, 5), await RaceAsync(6, _ => AskCreditAsync(_ann, invoice.Id, (visit.LineId, visit.Charged))));

        var note = await WithAsync(c => c.CreditNotes.Select(n => n.Id).SingleAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => CreditsAsync(_ann, s => s.ApproveAsync(note, null)));
        Assert.Equal((1, 3), await RaceAsync(4, _ => CreditsAsync(_boss, s => s.ApproveAsync(note, null))));
        var after = await GetAsync(invoice.Id);
        Assert.Equal((InvoiceStatus.Paid, visit.Charged, 187.34m - visit.Charged - 100), (after.Status, after.CreditedAmount, after.BalanceDue));
        Assert.True(after.BalanceDue < 0); // the patient paid too much now, which can be refunded
        Assert.Equal((187.34m, 100m), (after.TotalAmount, after.LineItems.Single(l => l.Id == visit.LineId).TotalPrice)); // as issued
        await Assert.ThrowsAsync<InvalidOperationException>(() => PayAsync(invoice.Id, 1, _ann));
        await Assert.ThrowsAsync<InvalidOperationException>(() => WithAsync(c => new BillingService(c).VoidInvoiceAsync(invoice.Id)));

        var test = creditable.Lines.Single(l => l.Code == "TEST");
        await CreditsAsync(_boss, async s => await s.ApproveAsync((await AskCreditAsync(_ann, invoice.Id, (test.LineId, test.Charged))).Id, null));
        after = await GetAsync(invoice.Id);
        Assert.Equal((InvoiceStatus.Credited, -100m), (after.Status, after.BalanceDue));
        Assert.Equal(100, (await ReportsAsync(r => r.GetBalancesAsync())).CreditBalances);
        await AssertBooksAgreeAsync();
    }

    [PostgresFact]
    public async Task ACancelledOrder_IsCredited_AndNeverChargedAgain()
    {
        var encounter = TestFixtures.CreateEncounter(patientId: _patient.Id, attendingDoctorId: _doctor.Id);
        await AddAsync(encounter);
        await AddAsync(new AutomaticPrice { Source = ChargeSource.Imaging, SourceKey = "XRay", ChargeItemId = _visit.Id });
        var order = Guid.NewGuid();
        Task ChargeAsync() => WithAsync(async c =>
        {
            await using var transaction = await c.BeginLockedAsync([], default);
            await c.ChargeAsync(ChargeSource.Imaging, order, "XRay", encounter.Id, "X-ray", 1, _doctor.Id, default);
            await c.SaveChangesAsync();
            await transaction!.CommitAsync();
            return 0;
        });
        await ChargeAsync();
        var invoice = await WithAsync(async c => await new BillingService(c).IssueInvoiceAsync(await c.Invoices.Select(i => i.Id).SingleAsync()));
        await WithAsync(async c =>
        {
            await using var transaction = await c.BeginLockedAsync([], default);
            await c.RemoveChargeAsync(ChargeSource.Imaging, order, default);
            await c.SaveChangesAsync();
            await transaction!.CommitAsync();
            return 0;
        });
        Assert.Single(await WithAsync(c => new VisitChargeService(c).GetOpenAsync()));

        var line = invoice.LineItems.Single().Id;
        async Task CreditAsync(decimal amount) => await CreditsAsync(_boss, async s => await s.ApproveAsync((await AskCreditAsync(_ann, invoice.Id, (line, amount))).Id, null));
        await CreditAsync(40);
        Assert.Single(await WithAsync(c => new VisitChargeService(c).GetOpenAsync())); // part of it is still to be decided
        await CreditAsync(60);
        Assert.Empty(await WithAsync(c => new VisitChargeService(c).GetOpenAsync()));
        await ChargeAsync();
        Assert.Equal((1, 1), await WithAsync(async c => (await c.VisitCharges.CountAsync(), await c.InvoiceLineItems.CountAsync())));
    }

    [PostgresFact]
    public async Task AShift_KnowsItsCash_WhateverHappensWhileItIsCounted()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => CashierAsync(_ann, s => s.OpenAsync(new OpenShiftRequest(-1))));
        Assert.Equal((1, 4), await RaceAsync(5, _ => CashierAsync(_ann, s => s.OpenAsync(new OpenShiftRequest(50)))));
        var shift = (await CashierAsync(_ann, s => s.GetCurrentAsync()))!.Shift.Id;
        var first = await PayAsync((await InvoiceAsync()).Id, 100, _ann);
        var second = await PayAsync((await InvoiceAsync()).Id, 30, _ann);
        await PayAsync(second.Id, 20, _ann, PaymentMethod.Card);
        await PayAsync(second.Id, 10, _ben); // outside any shift

        // A wrong payment comes out of the open drawer again; Ben's refund in cash leaves Ann's drawer alone.
        async Task ApproveAsync(Task<RefundResponse> asked) { var id = (await asked).Id; await RefundsAsync(_boss, s => s.ApproveAsync(id, null)); }
        await ApproveAsync(AskAsync(_ann, second.Payments.Single().Id, 30, RefundKind.Reversal));
        var refund = await AskAsync(_ann, first.Payments.Single().Id, 25);
        await RefundsAsync(_boss, s => s.ApproveAsync(refund.Id, null));
        await CashierAsync(_ben, s => s.OpenAsync(new OpenShiftRequest(100)));
        await RefundsAsync(_ben, s => s.CloseAsync(refund.Id, new CloseRefundRequest(false, PaymentMethod.Cash)));
        Assert.Equal((150m, 75m), ((await CashierAsync(_ann, s => s.GetCurrentAsync()))!.Shift.ExpectedCash, (await CashierAsync(_ben, s => s.GetCurrentAsync()))!.Shift.ExpectedCash));

        var problem = await Assert.ThrowsAsync<InvalidOperationException>(() => CashierAsync(_ann, s => s.CloseAsync(new CloseShiftRequest(shift, 148))));
        Assert.Contains("2.00 is missing", problem.Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => CashierAsync(_ben, s => s.CloseAsync(new CloseShiftRequest(shift, 150)))); // not Ben's

        // Payments and the count at the same moment: each payment is in the count or outside the shift.
        var invoices = new List<Guid>();
        for (var i = 0; i < 6; i++) invoices.Add((await InvoiceAsync()).Id);
        await Task.WhenAll(
            RaceAsync(6, i => PayAsync(invoices[i], 1, _ann)),
            RaceAsync(1, _ => CashierAsync(_ann, s => s.CloseAsync(new CloseShiftRequest(shift, 148, "Wrong change")))));
        var report = (await CashierAsync(_boss, s => s.GetAsync(shift)))!;
        Assert.Equal(report.Shift.ExpectedCash, 50 + report.Entries.Where(e => e.Method == PaymentMethod.Cash).Sum(e => e.Amount));
        Assert.Equal((148m - report.Shift.ExpectedCash, "Wrong change"), (report.Shift.Variance, report.VarianceExplanation));
        Assert.Equal(20, report.Methods.Single(m => m.Method == PaymentMethod.Card).Net);

        // Reversing a payment of a closed shift does not change its report.
        var byCard = await WithAsync(c => c.Payments.Where(p => p.ShiftId == shift && p.Method == PaymentMethod.Card).Select(p => p.Id).SingleAsync());
        await ApproveAsync(AskAsync(_ann, byCard, 20, RefundKind.Reversal));
        Assert.Equal(report.Entries, (await CashierAsync(_boss, s => s.GetAsync(shift)))!.Entries);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => CashierAsync(_ann, s => s.ReviewAsync(shift, null)));
        Assert.Equal((1, 3), await RaceAsync(4, _ => CashierAsync(_ben, s => s.ReviewAsync(shift, "Fine"))));

        await SetAsync(HospitalSetting.CashNeedsShift, "true");
        await Assert.ThrowsAsync<InvalidOperationException>(() => PayAsync(invoices[0], 1, _ann));
        await PayAsync(invoices[0], 1, _ann, PaymentMethod.Card);
        await AssertBooksAgreeAsync();
    }

    [PostgresFact]
    public async Task RecordedMoney_CannotBeRewritten_EvenInTheDatabase()
    {
        var invoice = await PayAsync((await InvoiceAsync()).Id, 100, _ann);
        var refund = await AskAsync(_ann, invoice.Payments.Single().Id, 10);
        await RefundsAsync(_boss, s => s.ApproveAsync(refund.Id, null));
        await AskCreditAsync(_ann, invoice.Id, (invoice.LineItems.Single().Id, 10));
        await using var context = _database.CreateContext();
        foreach (var sql in new[]
        {
            """UPDATE "Payments" SET "Amount" = 1""", """DELETE FROM "Payments" """, """UPDATE "PaymentAdjustments" SET "Amount" = 1""",
            """DELETE FROM "PaymentAdjustments" """, """UPDATE "CreditNoteLines" SET "Amount" = 1""", """DELETE FROM "CreditNoteLines" """
        })
            Assert.Contains("never changed", (await Assert.ThrowsAsync<Npgsql.PostgresException>(() => context.Database.ExecuteSqlRawAsync(sql))).MessageText);
    }

    [PostgresFact]
    public async Task EveryReport_AddsUpToTheRecords()
    {
        // Two departments, an invoice from before departments were kept, a draft, a voided one, and corrections of each kind.
        var (surgery, medicine) = (new Department { Name = "Surgery" }, new Department { Name = "Medicine" });
        var encounter = TestFixtures.CreateEncounter(patientId: _patient.Id, attendingDoctorId: _doctor.Id);
        var employee = new EmployeeRecord { UserId = _doctor.Id, DepartmentId = surgery.Id, EmployeeNumber = "E1", JobTitle = "Surgeon" };
        await AddAsync(surgery, medicine, encounter, employee);
        var random = new Random(13);
        var ids = new List<Guid>();
        for (var i = 0; i < 12; i++) ids.Add((await InvoiceAsync(random.Next(0, 3000) / 100m, random.Next(0, 1500) / 100m, (_visit, 1), (_test, random.Next(1, 4)))).Id);
        var inSurgery = await WithAsync(async c =>
        {
            var billing = new BillingService(c);
            var made = await billing.CreateInvoiceAsync(new CreateInvoiceRequest(_patient.Id, _ann.Id, encounter.Id));
            await billing.AddLineItemAsync(made.Id, new AddLineItemRequest(_visit.Id));
            await billing.IssueInvoiceAsync(made.Id);
            await billing.CreateInvoiceAsync(new CreateInvoiceRequest(_patient.Id, _ann.Id)); // a draft
            return made.Id;
        });
        await WithAsync(c => c.EmployeeRecords.ExecuteUpdateAsync(s => s.SetProperty(e => e.DepartmentId, medicine.Id))); // moved later
        var legacy = TestFixtures.CreateInvoice(patientId: _patient.Id, createdByUserId: _ann.Id, status: InvoiceStatus.Issued, totalAmount: 70);
        (legacy.EncounterId, legacy.SubtotalAmount, legacy.CreatedAtUtc, legacy.DueDate) = (encounter.Id, 70, DateTime.UtcNow.AddDays(-45), DateTime.UtcNow.AddDays(5));
        await AddAsync(legacy);
        await AddAsync(new InvoiceLineItem { InvoiceId = legacy.Id, ChargeItemId = _visit.Id, Description = "Old", UnitPrice = 70, TotalPrice = 70 });
        await WithAsync(c => new BillingService(c).VoidInvoiceAsync(ids[0]));

        foreach (var id in ids.Skip(1))
        {
            var invoice = await GetAsync(id);
            await PayAsync(id, random.Next(100, 5000) / 100m, _ann, random.Next(2) == 0 ? PaymentMethod.Cash : PaymentMethod.Card);
            if (random.Next(2) == 0) await PayAsync(id, 7.77m, _ben, PaymentMethod.MobileMoney);
            var payment = (await GetAsync(id)).Payments[0];
            var line = invoice.LineItems[random.Next(2)].Id;
            await CreditsAsync(_boss, async s => await s.ApproveAsync((await AskCreditAsync(_ann, id, (line, 3.33m))).Id, null));
            await AskCreditAsync(_ann, id, (line, 1)); // only asked for, so it counts nowhere
            var refund = random.Next(2) == 0 ? await AskAsync(_ann, payment.Id, 0.5m) : await AskAsync(_ann, payment.Id, payment.Amount, RefundKind.Reversal);
            await RefundsAsync(_boss, s => s.ApproveAsync(refund.Id, null));
            if (refund.Kind == RefundKind.Refund && random.Next(2) == 0) await RefundsAsync(_boss, s => s.CloseAsync(refund.Id, new CloseRefundRequest(true, Note: "No")));
        }
        var provider = TestFixtures.CreateInsuranceProvider();
        var policy = new PatientInsurance { PatientId = _patient.Id, ProviderId = provider.Id, PolicyNumber = "P" };
        await AddAsync(provider, policy);
        await AddAsync(
            new InsuranceClaim { InvoiceId = ids[1], PatientInsuranceId = policy.Id, ClaimNumber = "1", Status = ClaimStatus.Approved, ApprovedAmount = 30 },
            new InsuranceClaim { InvoiceId = ids[2], PatientInsuranceId = policy.Id, ClaimNumber = "2", Status = ClaimStatus.Approved, ApprovedAmount = 999_999 },
            new InsuranceClaim { InvoiceId = ids[3], PatientInsuranceId = policy.Id, ClaimNumber = "3", Status = ClaimStatus.Submitted });

        var period = new PeriodQuery(_clock.Today.AddDays(-1), _clock.Today.AddDays(1));
        var all = new PeriodQuery(_clock.Today.AddDays(-60), _clock.Today.AddDays(1));
        await AssertBooksAgreeAsync();
        await using var context = _database.CreateContext();
        var payments = await context.Payments.SumAsync(p => p.Amount);
        var adjustments = await context.PaymentAdjustments.SumAsync(a => a.Amount);
        var counting = await context.Invoices.Where(i => i.Status != InvoiceStatus.Draft && i.Status != InvoiceStatus.Voided).ToListAsync();
        var approved = await context.CreditNotes.Where(n => n.Status == CreditNoteStatus.Approved).SumAsync(n => n.Amount);

        var collections = await ReportsAsync(r => r.GetCollectionsAsync(period));
        Assert.Equal((payments, payments + adjustments), (collections.Methods.Sum(m => m.Received), collections.Methods.Sum(m => m.Net)));
        Assert.Equal(collections.Methods.Sum(m => m.Net), collections.Days.SelectMany(d => d.Methods).Sum(m => m.Net));
        Assert.Equal(await context.Invoices.SumAsync(i => i.PaidAmount), collections.Methods.Sum(m => m.Net));
        Assert.Equal(await context.Refunds.Where(r => r.Kind == RefundKind.Refund && r.Status == RefundStatus.Approved).SumAsync(r => r.Amount), collections.WaitingToGoBack);
        var corrections = await ReportsAsync(r => r.GetCorrectionsAsync(period));
        Assert.Equal((adjustments, approved), (corrections.Adjustments.Sum(a => a.Amount), corrections.Credits.Sum(n => n.Amount)));
        Assert.Equal(-adjustments, collections.Methods.Sum(m => m.Refunded + m.Reversed));

        var revenue = await ReportsAsync(r => r.GetRevenueAsync(all));
        foreach (var rows in new[] { revenue.ByDepartment, revenue.ByService })
            Assert.Equal((counting.Sum(i => i.TotalAmount), approved), (rows.Sum(r => r.Invoiced), rows.Sum(r => r.Credited)));
        Assert.Equal(100, revenue.ByDepartment.Single(d => d.Name == "Surgery").Invoiced); // kept from the day of issue
        Assert.Equal(70, revenue.ByDepartment.Single(d => d.Name == "Medicine").Invoiced); // not known, so where the doctor is now
        Assert.Equal(counting.Sum(i => i.TotalAmount) - 70, (await ReportsAsync(r => r.GetRevenueAsync(period))).ByService.Sum(r => r.Invoiced));

        var balances = await ReportsAsync(r => r.GetBalancesAsync());
        var owed = counting.Sum(i => i.TotalAmount - i.CreditedAmount - i.PaidAmount);
        Assert.Equal(owed, balances.Total - balances.CreditBalances);
        Assert.Equal(revenue.ByService.Sum(r => r.Net) - collections.Methods.Sum(m => m.Net), owed); // revenue less collections is what is owed
        var row = balances.Patients.Single();
        Assert.Equal((row.Balance, 70m), (row.Ages.Sum(), row.Ages[1])); // the old invoice is 45 days old
        Assert.Equal((row.Insurer, row.Undecided), (balances.Insurers.Sum(i => i.Approved), balances.Insurers.Sum(i => i.Undecided)));
        Assert.True(row.Insurer > 30 && row.Undecided > 0 && row.Patient > 0);
        await SetAsync(HospitalSetting.DebtFromDueDate, "true");
        Assert.Equal(row.Balance, (await ReportsAsync(r => r.GetBalancesAsync())).Patients.Single().Ages[0]); // not due yet

        // The overview that existed before says the same.
        var overview = await WithAsync(c => new AnalyticsService(c, _clock).GetRevenueReportAsync());
        Assert.Equal((payments + adjustments, balances.Total), (overview.TotalRevenue, overview.OutstandingBalance));

        // A total that somebody changed behind the application's back is found.
        await context.Invoices.Where(i => i.Id == inSurgery).ExecuteUpdateAsync(s => s.SetProperty(i => i.PaidAmount, 5));
        Assert.Equal((inSurgery, 5m, 0m), (await ReportsAsync(r => r.CheckAsync())).Select(d => (d.InvoiceId, d.Paid, d.PaidByRecords)).Single());
    }
}
