using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Extensions;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>Care puts itself on one draft invoice for each visit, once, whoever clicks at the same moment.</summary>
public sealed class PostgresChargeTests : IAsyncLifetime
{
    private static readonly HospitalClock Clock = new(time: new FixedTime(VisitSample.Now));

    private readonly PostgresDatabase _database = new();
    private readonly User _doctor = TestFixtures.CreateUser(role: UserRoles.Doctor);
    private readonly Patient _patient = TestFixtures.CreatePatient();
    private readonly Medication _medication = TestFixtures.CreateMedication();
    private readonly LabOrderPanel _panel = TestFixtures.CreateLabOrderPanel(code: "FBC", name: "Full blood count");
    private readonly LabOrderPanel _unpriced = TestFixtures.CreateLabOrderPanel(code: "NEW", name: "New test");
    private Appointment _visit = null!;
    private ClinicalEncounter _encounter = null!;

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        if (PostgresDatabase.Server is null) return;
        await using var services = new ServiceCollection().AddLogging()
            .AddScoped(_ => _database.CreateContext()).BuildServiceProvider();
        await services.InitializeHospitalDatabaseAsync();

        _visit = TestFixtures.CreateAppointment(patientId: _patient.Id, doctorUserId: _doctor.Id, status: AppointmentStatus.InProgress);
        (_visit.ScheduledAtUtc, _visit.ArrivedAtUtc) = (VisitSample.Now, VisitSample.Now);
        _encounter = TestFixtures.CreateEncounter(patientId: _patient.Id, attendingDoctorId: _doctor.Id, appointmentId: _visit.Id);
        _encounter.EncounterType = EncounterType.Outpatient;
        await AddAsync(_doctor, TestUser.Admin.ToAccount(), _patient, _medication, _panel, _unpriced);
        await AddAsync(_visit);
        await AddAsync(_encounter);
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

    private Task SetPriceAsync(string source, string key, string? code, string? previous = null) =>
        WithAsync(async c => { await new VisitChargeService(c).SetPricesAsync(source, [new AutomaticPriceChange(key, code, previous)]); return 0; });

    private async Task SetAllPricesAsync()
    {
        await AddAsync(
            TestFixtures.CreateChargeItem(code: "CONS", description: "Consultation", unitPrice: 20),
            TestFixtures.CreateChargeItem(code: "LAB", description: "Laboratory test", unitPrice: 15),
            TestFixtures.CreateChargeItem(code: "XR", description: "X-ray", unitPrice: 40),
            TestFixtures.CreateChargeItem(code: "PILL", description: "Medicine", unitPrice: 0.25m));
        await SetPriceAsync(ChargeSource.Consultation, EncounterType.Outpatient, "CONS");
        await SetPriceAsync(ChargeSource.Lab, _panel.Id.ToString(), "lab"); // codes are found in any case
        await SetPriceAsync(ChargeSource.Imaging, ImagingModality.XRay, "XR");
        await SetPriceAsync(ChargeSource.Medication, _medication.Id.ToString(), "PILL");
    }

    private Task<LabOrderResponse> OrderLabAsync(LabOrderPanel? panel = null) =>
        WithAsync(c => new LabService(c).CreateOrderAsync(new CreateLabOrderRequest(_encounter.Id, _patient.Id, _doctor.Id, (panel ?? _panel).Id)));

    private Task<LabOrderResponse> CancelLabAsync(Guid id) => WithAsync(c => new LabService(c).CancelOrderAsync(id));

    private Task<List<Invoice>> InvoicesAsync() =>
        WithAsync(c => c.Invoices.AsNoTracking().Include(i => i.LineItems).OrderBy(i => i.CreatedAtUtc).ToListAsync());

    private Task<IReadOnlyList<OpenChargeResponse>> OpenAsync() => WithAsync(c => new VisitChargeService(c).GetOpenAsync());

    /// <summary>All at once, each with its own connection; how many were not refused.</summary>
    private static async Task<int> CountSuccessesAsync(IEnumerable<Func<Task>> actions) =>
        (await Task.WhenAll(actions.Select(async action =>
        {
            try { await action(); return true; }
            catch (InvalidOperationException) { return false; }
            catch (DbUpdateConcurrencyException) { return false; }
        }))).Count(ok => ok);

    [PostgresFact]
    public async Task AVisit_EndsUpOnOneDraft_WithEachThingOnce()
    {
        await SetAllPricesAsync();
        var prescription = TestFixtures.CreatePrescription(encounterId: _encounter.Id, patientId: _patient.Id, prescribedByUserId: _doctor.Id, medicationId: _medication.Id);
        await AddAsync(prescription);

        // Orders, dispensing with a double click, and completing from two screens, all at the same moment.
        var succeeded = await CountSuccessesAsync(
        [
            () => OrderLabAsync(), () => OrderLabAsync(),
            () => WithAsync(c => new ImagingService(c).CreateRequestAsync(new CreateImagingRequestRequest(_encounter.Id, _patient.Id, _doctor.Id, ImagingModality.XRay, "Chest"))),
            () => DispenseAsync(prescription.Id), () => DispenseAsync(prescription.Id),
            () => WithAsync(c => TestServices.Appointments(c, Clock).PatchStatusAsync(_visit.Id, new PatchAppointmentStatusRequest(AppointmentStatus.Completed))),
            () => WithAsync(c => TestServices.Encounters(c, Clock).CloseAsync(_encounter.Id))
        ]);

        Assert.Equal(5, succeeded);
        var draft = Assert.Single(await InvoicesAsync());
        Assert.Equal((InvoiceStatus.Draft, 97.5m, 97.5m), (draft.Status, draft.SubtotalAmount, draft.TotalAmount));
        Assert.Equal(["Consultation: Outpatient", "Laboratory test: Full blood count", "Laboratory test: Full blood count", "Medicine: Amoxicillin 500 mg", "X-ray: XRay"],
            draft.LineItems.Select(l => l.Description).Order(StringComparer.Ordinal));
        Assert.Equal((30, 7.5m), draft.LineItems.Where(l => l.UnitPrice == 0.25m).Select(l => (l.Quantity, l.TotalPrice)).Single());
        Assert.Empty(await OpenAsync());

        // A second encounter for the same appointment is still the same visit.
        var again = await WithAsync(c => TestServices.Encounters(c, Clock).OpenForAppointmentAsync(_visit.Id));
        await WithAsync(c => TestServices.Encounters(c, Clock).CloseAsync(again.Id));
        Assert.Equal(5, Assert.Single(await InvoicesAsync()).LineItems.Count);
    }

    private Task<PrescriptionResponse> DispenseAsync(Guid id) =>
        WithAsync(c => new PrescriptionService(c, Clock).DispenseAsync(id, new DispensePrescriptionRequest(30, _doctor.Id)));

    [PostgresFact]
    public async Task WithoutPrices_NothingIsCharged_AndNothingIsListed()
    {
        await CancelLabAsync((await OrderLabAsync()).Id);
        await WithAsync(c => TestServices.Encounters(c, Clock).CloseAsync(_encounter.Id));

        Assert.Empty(await InvoicesAsync());
        Assert.Empty(await OpenAsync());
        Assert.Equal(0, await WithAsync(c => c.VisitCharges.CountAsync()));
    }

    [PostgresFact]
    public async Task CancellingAnOrder_TakesItOffTheDraft_ButNeverChangesAnIssuedInvoice()
    {
        await SetAllPricesAsync();
        var first = await OrderLabAsync();
        var second = await OrderLabAsync();

        Assert.Equal(4, await CountSuccessesAsync(Enumerable.Repeat<Func<Task>>(() => CancelLabAsync(first.Id), 4)));
        var draft = Assert.Single(await InvoicesAsync());
        Assert.Equal((1, 15m), (draft.LineItems.Count, draft.TotalAmount));

        await WithAsync(c => new BillingService(c).IssueInvoiceAsync(draft.Id));
        await CancelLabAsync(second.Id);
        Assert.Equal((InvoiceStatus.Issued, 15m), (await InvoicesAsync()).Select(i => (i.Status, i.TotalAmount)).Single());
        var open = Assert.Single(await OpenAsync());
        Assert.True(open.CancelledAfterIssue);
        Assert.Equal(draft.InvoiceNumber, open.InvoiceNumber);
        await Assert.ThrowsAsync<InvalidOperationException>(() => WithAsync(c => new VisitChargeService(c).BillAsync(open.Id, _doctor.Id)));
        await WithAsync(async c => { await new VisitChargeService(c).DismissAsync(open.Id); return 0; });
        Assert.Empty(await OpenAsync());

        // What comes after the invoice was issued starts a new draft.
        await OrderLabAsync();
        Assert.Equal([InvoiceStatus.Issued, InvoiceStatus.Draft], (await InvoicesAsync()).Select(i => i.Status));
    }

    [PostgresFact]
    public async Task OrdersAndAccounts_AtTheSameMoment_LoseNothing()
    {
        await SetAllPricesAsync();
        await OrderLabAsync();
        var draft = (await InvoicesAsync()).Single();

        var orders = Enumerable.Repeat<Func<Task>>(() => OrderLabAsync(), 6).ToList();
        var ordered = CountSuccessesAsync(orders);
        var issued = CountSuccessesAsync([() => WithAsync(c => new BillingService(c).IssueInvoiceAsync(draft.Id))]);
        Assert.Equal(6, await ordered); // the doctor is never refused
        await issued;

        var invoices = await InvoicesAsync();
        Assert.Equal(7, invoices.Sum(i => i.LineItems.Count));
        Assert.All(invoices, i => Assert.Equal(i.LineItems.Sum(l => l.TotalPrice), i.TotalAmount));
        Assert.InRange(invoices.Count, 1, 2);
    }

    [PostgresFact]
    public async Task AMissingPrice_IsListed_AndCanBeBilledOnce_WhenThereIsOne()
    {
        await SetAllPricesAsync();
        await OrderLabAsync(_unpriced);
        Assert.Empty(await InvoicesAsync());
        var open = Assert.Single(await OpenAsync());
        Assert.Equal(("New test", null), (open.Description, open.UnitPrice));
        await Assert.ThrowsAsync<InvalidOperationException>(() => WithAsync(c => new VisitChargeService(c).BillAsync(open.Id, _doctor.Id)));

        await SetPriceAsync(ChargeSource.Lab, _unpriced.Id.ToString(), "XR");
        Assert.Equal(1, await CountSuccessesAsync(Enumerable.Repeat<Func<Task>>(
            () => WithAsync(c => new VisitChargeService(c).BillAsync(open.Id, _doctor.Id)), 5)));
        Assert.Equal(40, Assert.Single(await InvoicesAsync()).TotalAmount);
    }

    [PostgresFact]
    public async Task WhatAccountsDecide_Stays()
    {
        await SetAllPricesAsync();
        var order = await OrderLabAsync();
        await OrderLabAsync();
        var draft = Assert.Single(await InvoicesAsync());

        // Removed by accounts: it does not come back, and cancelling the order later is fine.
        var line = await WithAsync(c => c.VisitCharges.Where(v => v.SourceId == order.Id).Select(v => v.InvoiceLineItemId!.Value).SingleAsync());
        var response = await WithAsync(c => new BillingService(c).RemoveLineItemAsync(draft.Id, line));
        Assert.Equal(15, response.TotalAmount);
        await CancelLabAsync(order.Id);
        Assert.Equal(15, Assert.Single(await InvoicesAsync()).TotalAmount);

        // Changing a discount keeps the subtotal.
        response = await WithAsync(c => new BillingService(c).UpdateInvoiceAsync(draft.Id, new UpdateInvoiceRequest(5, 0, null, null)));
        Assert.Equal((15m, 10m), (response.SubtotalAmount, response.TotalAmount));

        // Voiding does not lose what was done.
        await WithAsync(c => new BillingService(c).VoidInvoiceAsync(draft.Id));
        var open = Assert.Single(await OpenAsync());
        Assert.Equal((false, draft.InvoiceNumber), (open.CancelledAfterIssue, open.InvoiceNumber));
        var newInvoice = await WithAsync(c => new VisitChargeService(c).BillAsync(open.Id, _doctor.Id));
        Assert.NotEqual(draft.Id, newInvoice);
    }

    [PostgresFact]
    public async Task Prices_AreChecked_AndAreNotOverwrittenUnseen()
    {
        await SetAllPricesAsync();
        var key = _panel.Id.ToString();
        await Assert.ThrowsAsync<ArgumentException>(() => SetPriceAsync(ChargeSource.Lab, key, "NOPE", "LAB"));
        await Assert.ThrowsAsync<ArgumentException>(() => SetPriceAsync(ChargeSource.Lab, Guid.NewGuid().ToString(), "LAB"));
        await Assert.ThrowsAsync<ArgumentException>(() => SetPriceAsync("Parking", "x", "LAB"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => SetPriceAsync(ChargeSource.Lab, key, "XR", previous: null));

        var page = await WithAsync(c => new VisitChargeService(c).GetPricesAsync(ChargeSource.Lab, "blood", 1));
        Assert.Equal(("Full blood count", "LAB", 15m), page.Items.Select(r => (r.Name, r.ChargeItemCode, r.UnitPrice!.Value)).Single());
        await SetPriceAsync(ChargeSource.Lab, key, null, "LAB");
        await OrderLabAsync();
        Assert.Empty(await InvoicesAsync());
    }

    [PostgresFact]
    public async Task Payments_AtTheSameMoment_NeverExceedTheInvoice_AndEachHasItsReceipt()
    {
        await SetAllPricesAsync();
        for (var i = 0; i < 4; i++) await OrderLabAsync(); // 60.00
        var id = (await InvoicesAsync()).Single().Id;
        await WithAsync(c => new BillingService(c).IssueInvoiceAsync(id));

        Assert.Equal(3, await CountSuccessesAsync(Enumerable.Repeat<Func<Task>>(
            () => WithAsync(c => new BillingService(c).RecordPaymentAsync(new RecordPaymentRequest(id, 20, PaymentMethod.Cash, _doctor.Id))), 5)));

        var invoice = (await WithAsync(c => new BillingService(c).GetInvoiceByIdAsync(id)))!;
        Assert.Equal((InvoiceStatus.Paid, 60m, 0m), (invoice.Status, invoice.PaidAmount, invoice.BalanceDue));
        var receipts = new List<PaymentReceipt>();
        foreach (var payment in invoice.Payments) receipts.Add((await WithAsync(c => new BillingService(c).GetReceiptAsync(id, payment.Id)))!);
        Assert.Equal([40m, 20m, 0m], receipts.Select(r => r.BalanceAfter).OrderDescending());
        Assert.All(receipts, r => Assert.Equal(60, r.PaidBefore + r.Amount + r.BalanceAfter));
        Assert.Equal(3, receipts.Select(r => r.ReceiptNumber).Distinct().Count());
        Assert.Null(await WithAsync(c => new BillingService(c).GetReceiptAsync(Guid.NewGuid(), invoice.Payments[0].Id)));
    }
}
