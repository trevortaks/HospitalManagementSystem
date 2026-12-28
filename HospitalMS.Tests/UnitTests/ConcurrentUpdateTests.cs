using HospitalMS.API.Infrastructure;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace HospitalMS.Tests.UnitTests;

/// <summary>
/// Another request changes the row between this one's read and its save. The InMemory provider has no
/// xmin, so the interceptor plays both the other request and the refused save.
/// </summary>
public sealed class ConcurrentUpdateTests
{
    private readonly string _database = TestFixtures.CreateDatabaseName();
    private readonly User _user = TestFixtures.CreateUser(role: "Pharmacist");
    private readonly InventoryItem _item;

    public ConcurrentUpdateTests()
    {
        var category = TestFixtures.CreateInventoryCategory();
        _item = TestFixtures.CreateInventoryItem(categoryId: category.Id, currentStock: 10);
        using var context = Open();
        context.AddRange(_user, category, _item);
        context.SaveChanges();
    }

    [Fact]
    public async Task StockOut_CountsTheOtherRequestToo()
    {
        await using var context = Open(new OtherRequest(times: 1, TakeStock(4)));

        var result = await new InventoryService(context, new HospitalClock()).StockOutAsync(new StockOutRequest(_item.Id, 5, PerformedByUserId: _user.Id));

        Assert.Equal(1, result.StockAfter);
        await using var check = Open();
        Assert.Equal(1, (await check.InventoryItems.SingleAsync()).CurrentStock);
        Assert.Single(await check.StockTransactions.ToListAsync());
    }

    [Fact]
    public async Task StockOut_IsRefused_WhenTheOtherRequestTookTheStock()
    {
        await using var context = Open(new OtherRequest(times: 1, TakeStock(8)));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => new InventoryService(context, new HospitalClock()).StockOutAsync(new StockOutRequest(_item.Id, 5, PerformedByUserId: _user.Id)));

        await using var check = Open();
        Assert.Equal(2, (await check.InventoryItems.SingleAsync()).CurrentStock);
        Assert.Empty(await check.StockTransactions.ToListAsync());
    }

    [Fact]
    public async Task StockOut_GivesUpWithAMessage_WhenItNeverGetsThrough()
    {
        await using var context = Open(new OtherRequest(times: int.MaxValue, () => { }));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new InventoryService(context, new HospitalClock()).StockOutAsync(new StockOutRequest(_item.Id, 5, PerformedByUserId: _user.Id)));

        Assert.Contains("try again", error.Message);
    }

    [Fact]
    public void OtherSaves_AnswerConflictInsteadOfAServerError()
    {
        var context = new ExceptionContext(
            new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()), [])
        {
            Exception = new DbUpdateConcurrencyException()
        };

        new ConcurrentUpdateFilter().OnException(context);

        Assert.True(context.ExceptionHandled);
        Assert.IsType<ConflictObjectResult>(context.Result);
    }

    private Action TakeStock(int quantity) => () =>
    {
        using var other = Open();
        other.InventoryItems.Single().CurrentStock -= quantity;
        other.SaveChanges();
    };

    private HospitalDbContext Open(params IInterceptor[] interceptors) => new(
        new DbContextOptionsBuilder<HospitalDbContext>(TestFixtures.CreateInMemoryOptions(_database))
            .AddInterceptors(interceptors).Options);

    private sealed class OtherRequest(int times, Action change) : SaveChangesInterceptor
    {
        private int _left = times;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (_left-- <= 0) return ValueTask.FromResult(result);
            change();
            throw new DbUpdateConcurrencyException();
        }
    }
}
