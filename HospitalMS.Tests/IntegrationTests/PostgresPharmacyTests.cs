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

/// <summary>Dispensing from stock on a real database: once each, first to expire first, and never without a trace.</summary>
public sealed class PostgresPharmacyTests : IAsyncLifetime
{
    private static readonly DateOnly Today = new(2027, 1, 4);
    private static readonly HospitalClock Clock = new(time: new FixedTime(VisitSample.Now));

    private readonly PostgresDatabase _database = new();
    private readonly User _pharmacist = TestFixtures.CreateUser(role: UserRoles.Pharmacist);
    private readonly User _doctor = TestFixtures.CreateUser(role: UserRoles.Doctor);
    private readonly Patient _patient = TestFixtures.CreatePatient();
    private readonly Medication _medication = TestFixtures.CreateMedication();
    private readonly InventoryCategory _category = TestFixtures.CreateInventoryCategory();
    private InventoryItem _item = null!;
    private ClinicalEncounter _encounter = null!;

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        if (PostgresDatabase.Server is null) return;
        await using var services = new ServiceCollection().AddLogging()
            .AddScoped(_ => _database.CreateContext()).BuildServiceProvider();
        await services.InitializeHospitalDatabaseAsync();

        _item = TestFixtures.CreateInventoryItem(categoryId: _category.Id, currentStock: 100);
        _medication.InventoryItemId = _item.Id;
        _encounter = TestFixtures.CreateEncounter(patientId: _patient.Id, attendingDoctorId: _doctor.Id);
        await AddAsync(_pharmacist, _doctor, _patient, _category, _item, _medication, _encounter);
    }

    public Task DisposeAsync() => _database.DisposeAsync();

    private async Task AddAsync(params object[] entities)
    {
        await using var context = _database.CreateContext();
        context.AddRange(entities);
        await context.SaveChangesAsync();
    }

    private async Task<Guid> PrescribeAsync(Medication? medication = null)
    {
        var prescription = TestFixtures.CreatePrescription(
            encounterId: _encounter.Id, patientId: _patient.Id, prescribedByUserId: _doctor.Id, medicationId: (medication ?? _medication).Id);
        await AddAsync(prescription);
        return prescription.Id;
    }

    private async Task<PrescriptionResponse> DispenseAsync(Guid id, int quantity, Guid? batchId = null, string? reason = null)
    {
        await using var context = _database.CreateContext();
        return await new PrescriptionService(context, Clock).DispenseAsync(id, new DispensePrescriptionRequest(quantity, _pharmacist.Id, batchId, reason));
    }

    private async Task<T> WithInventoryAsync<T>(Func<InventoryService, Task<T>> action)
    {
        await using var context = _database.CreateContext();
        return await action(new InventoryService(context, Clock));
    }

    private Task<StockTransactionResponse> ReceiveAsync(int quantity, string? batch = null, DateOnly? expiry = null) =>
        WithInventoryAsync(s => s.StockInAsync(new StockInRequest(_item.Id, quantity, _pharmacist.Id, BatchNumber: batch, ExpiryDate: expiry)));

    private async Task<StockLevel> LevelAsync() => (await WithInventoryAsync(s => s.GetStockLevelAsync(_item.Id)))!;

    /// <summary>All at once, each with its own connection; how many were not refused.</summary>
    private static async Task<int> CountSuccessesAsync(IEnumerable<Func<Task>> actions) =>
        (await Task.WhenAll(actions.Select(async action =>
        {
            try { await action(); return true; }
            catch (InvalidOperationException) { return false; }
        }))).Count(ok => ok);

    [PostgresFact]
    public async Task ManyClicks_OnOnePrescription_DeductStockOnce()
    {
        var id = await PrescribeAsync();

        Assert.Equal(1, await CountSuccessesAsync(Enumerable.Repeat<Func<Task>>(() => DispenseAsync(id, 30), 8)));

        await using var context = _database.CreateContext();
        var movement = await context.StockTransactions.SingleAsync();
        Assert.Equal((70, StockTransactionType.Out, 30, 70, (Guid?)id, _pharmacist.Id), ((await LevelAsync()).CurrentStock,
            movement.Type, movement.Quantity, movement.StockAfter, movement.ReferenceId, movement.PerformedByUserId));
    }

    [PostgresFact]
    public async Task ManyPharmacists_UsingOneItem_AreAllCounted_AndTheHistoryAddsUp()
    {
        var ids = new List<Guid>();
        for (var i = 0; i < 10; i++) ids.Add(await PrescribeAsync());

        Assert.Equal(12, await CountSuccessesAsync(ids.Select<Guid, Func<Task>>(id => () => DispenseAsync(id, 5))
            .Append(() => ReceiveAsync(20, "A")).Append(() => ReceiveAsync(20, "A"))));

        Assert.Equal(90, (await LevelAsync()).CurrentStock);
        await using var context = _database.CreateContext();
        Assert.Equal(1, await context.StockBatches.CountAsync());
        var after = await context.StockTransactions.Select(t => new { t.StockAfter, t.Type }).ToListAsync();
        Assert.Equal(12, after.Count);
        Assert.Contains(after, t => t.StockAfter == 90);
        Assert.Equal(-50 + 40, await context.StockTransactions.SumAsync(t => t.Type == StockTransactionType.Out ? -t.Quantity : t.Quantity));
    }

    [PostgresFact]
    public async Task TooLittleStock_NeedsAReason_AndIsListedUntilSomeoneCountsTheItem()
    {
        var id = await PrescribeAsync();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => DispenseAsync(id, 130, reason: "  "));
        Assert.Contains("100", error.Message);
        Assert.Contains("30 too few", error.Message);
        await using (var context = _database.CreateContext())
        {
            Assert.Equal(PrescriptionStatus.Active, (await context.Prescriptions.SingleAsync()).Status);
            Assert.Empty(await context.StockTransactions.ToListAsync());
        }

        await DispenseAsync(id, 130, reason: "Delivery not entered yet");
        Assert.Equal((-30, 0), ((await LevelAsync()).CurrentStock, (await LevelAsync()).Available));
        var shortage = Assert.Single(await WithInventoryAsync(s => s.GetShortagesAsync(resolved: false)));
        Assert.Equal((30, "Delivery not entered yet"), (shortage.Quantity, shortage.Reason));

        // Entering the late delivery makes the stock right by itself; counting it settles the shortage.
        await ReceiveAsync(50);
        Assert.Equal(20, (await LevelAsync()).Available);
        await WithInventoryAsync(async s => { await s.ResolveShortageAsync(shortage.Id, new ResolveShortageRequest("Counted after the delivery", 19), _pharmacist.Id); return 0; });
        Assert.Equal(19, (await LevelAsync()).CurrentStock);
        Assert.Empty(await WithInventoryAsync(s => s.GetShortagesAsync(resolved: false)));
        Assert.Equal("Counted after the delivery", Assert.Single(await WithInventoryAsync(s => s.GetShortagesAsync(resolved: true))).Resolution);
        await Assert.ThrowsAsync<InvalidOperationException>(() => WithInventoryAsync(async s =>
        {
            await s.ResolveShortageAsync(shortage.Id, new ResolveShortageRequest("Again"), _pharmacist.Id);
            return 0;
        }));
    }

    [PostgresFact]
    public async Task Batches_AreUsedFirstToExpire_AndExpiredOnesNever()
    {
        await ReceiveAsync(10, "LATE", Today.AddDays(400));
        await ReceiveAsync(10, "SOON", Today); // its last day
        await ReceiveAsync(10, "OLD", Today.AddDays(-1));
        Assert.Equal((130, 120, 100), ((await LevelAsync()).CurrentStock, (await LevelAsync()).Available, (await LevelAsync()).Loose));

        await DispenseAsync(await PrescribeAsync(), 25);
        var level = await LevelAsync();
        Assert.Equal((105, 95), (level.CurrentStock, level.Loose));
        var old = Assert.Single(level.Batches);
        Assert.Equal(("OLD", 10, true), (old.BatchNumber, old.Quantity, old.IsExpired));

        // One prescription, one history line for each batch, each with the stock after it.
        var history = await WithInventoryAsync(s => s.GetTransactionsByItemAsync(_item.Id));
        Assert.Equal([("SOON", 10), ("LATE", 10), (null, 5)], history.Where(t => t.Type == StockTransactionType.Out)
            .OrderByDescending(t => t.StockAfter).Select(t => (t.BatchNumber, t.Quantity)));

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await DispenseAsync(await PrescribeAsync(), 1, old.Id));
        Assert.Equal("OLD", Assert.Single(await WithInventoryAsync(s => s.GetExpiringAsync(30))).BatchNumber);
        var writtenOff = await WithInventoryAsync(s => s.StockOutAsync(new StockOutRequest(_item.Id, 10, _pharmacist.Id, BatchId: old.Id)));
        Assert.Equal(StockTransactionType.Waste, writtenOff.Type);
        Assert.Empty(await WithInventoryAsync(s => s.GetExpiringAsync(30)));
    }

    [PostgresFact]
    public async Task TheChosenBatch_IsTheOneUsed_AndABatchHasOneExpiryDate()
    {
        await ReceiveAsync(10, "A", Today.AddDays(10));
        await ReceiveAsync(10, "B", Today.AddDays(20));
        var b = (await LevelAsync()).Batches.Single(x => x.BatchNumber == "B");

        await DispenseAsync(await PrescribeAsync(), 4, b.Id);
        Assert.Equal([("A", 10), ("B", 6)], (await LevelAsync()).Batches.Select(x => (x.BatchNumber, x.Quantity)));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await DispenseAsync(await PrescribeAsync(), 7, b.Id, "Any reason"));

        await DispenseAsync(await PrescribeAsync(), 5, Guid.Empty);
        Assert.Equal(95, (await LevelAsync()).Loose);

        await Assert.ThrowsAsync<InvalidOperationException>(() => ReceiveAsync(1, "B", Today.AddDays(21)));
        await Assert.ThrowsAsync<ArgumentException>(() => ReceiveAsync(1, null, Today.AddDays(21)));

        // A count of everything cannot be less than its batches; counting a batch corrects both.
        await Assert.ThrowsAsync<InvalidOperationException>(() => WithInventoryAsync(s => s.AdjustStockAsync(new AdjustStockRequest(_item.Id, 15, _pharmacist.Id))));
        await WithInventoryAsync(s => s.AdjustStockAsync(new AdjustStockRequest(_item.Id, 2, _pharmacist.Id, BatchId: b.Id)));
        Assert.Equal((107, 95), ((await LevelAsync()).CurrentStock, (await LevelAsync()).Loose));
    }

    [PostgresFact]
    public async Task AMedicationWithoutAStockItem_IsDispensedAsBefore()
    {
        var other = TestFixtures.CreateMedication(genericName: "Unlinked");
        await AddAsync(other);

        var result = await DispenseAsync(await PrescribeAsync(other), 5000);

        Assert.Equal((PrescriptionStatus.Dispensed, 5000), (result.Status, result.QuantityDispensed));
        Assert.Equal(100, (await LevelAsync()).CurrentStock);
        await Assert.ThrowsAsync<ArgumentException>(async () => await DispenseAsync(await PrescribeAsync(other), 0));
    }

    [PostgresFact]
    public async Task ADelivery_PutsEachLineInItsBatch()
    {
        var supplier = new Supplier { Name = "Pharma Ltd" };
        var order = new PurchaseOrder { SupplierId = supplier.Id, OrderedByUserId = _pharmacist.Id, OrderNumber = "PO-1", Status = PurchaseOrderStatus.Approved };
        var line = new PurchaseOrderLine { PurchaseOrderId = order.Id, InventoryItemId = _item.Id, Description = "x", QuantityOrdered = 30, UnitCost = 1, TotalCost = 30 };
        await AddAsync(supplier, order, line);

        foreach (var (quantity, batch) in new[] { (10, "A"), (20, "B") })
        {
            await using var context = _database.CreateContext();
            await new SupplyChainService(context).ReceiveGoodsAsync(new ReceiveGoodsRequest(
                order.Id, _pharmacist.Id, [new ReceivePOLineRequest(line.Id, quantity, batch, Today.AddDays(quantity))]));
        }

        var level = await LevelAsync();
        Assert.Equal((130, 100), (level.CurrentStock, level.Loose));
        Assert.Equal([("A", 10), ("B", 20)], level.Batches.Select(b => (b.BatchNumber, b.Quantity)));
    }
}
