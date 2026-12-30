using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Money;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>The day's rates at which patients may pay in another currency. A currency is accepted on the days that have a rate.</summary>
public interface IExchangeRateService
{
    Task<ExchangeRates> GetAsync(CancellationToken cancellationToken = default);
    /// <summary>For today. Payments that were taken already keep their rate.</summary>
    Task<ExchangeRates> SetAsync(SetExchangeRateRequest request, CancellationToken cancellationToken = default);
}

public sealed class ExchangeRateService(HospitalDbContext dbContext, ICurrentUser currentUser, HospitalClock clock) : IExchangeRateService
{
    public async Task<ExchangeRates> GetAsync(CancellationToken cancellationToken = default)
    {
        if (await dbContext.GetCurrencyAsync(cancellationToken) is not { } own) return new(null, [], []);
        var rates = dbContext.ExchangeRates.AsNoTracking().Where(r => r.BaseCurrency == own);
        var latest = await rates.Where(r => r.Id == rates.Where(o => o.Currency == r.Currency).Max(o => o.Id)).Include(r => r.SetByUser).ToListAsync(cancellationToken);
        var history = await rates.Include(r => r.SetByUser).OrderByDescending(r => r.Id).Take(60).ToListAsync(cancellationToken);
        return new(own, [.. latest.OrderBy(r => r.Currency, StringComparer.Ordinal).Select(ToResponse)], [.. history.Select(ToResponse)]);

        ExchangeRateResponse ToResponse(ExchangeRate r) => new(r.Currency, r.Rate, r.Day, r.Day == clock.Today, r.SetAtUtc, PersonName.Of(r.SetByUser));
    }

    public async Task<ExchangeRates> SetAsync(SetExchangeRateRequest request, CancellationToken cancellationToken = default)
    {
        var own = await dbContext.GetCurrencyAsync(cancellationToken) ?? throw new InvalidOperationException("Choose the hospital's own currency in the settings first.");
        if (request.Currency is null || !HospitalCurrency.All.ContainsKey(request.Currency)) throw new ArgumentException("Choose a currency from the list.");
        if (request.Currency == own) throw new ArgumentException("This is the hospital's own currency. It needs no rate.");
        if (request.Rate <= 0 || request.Rate >= 1_000_000_000 || request.Rate != Math.Round(request.Rate, 6))
            throw new ArgumentException("Enter the rate as a number above zero, with at most six decimals.");
        dbContext.ExchangeRates.Add(new ExchangeRate
        {
            BaseCurrency = own, Currency = request.Currency, Day = clock.Today, Rate = request.Rate, SetAtUtc = clock.UtcNow, SetByUserId = currentUser.Id
        });
        await dbContext.SaveChangesAsync(cancellationToken);
        return await GetAsync(cancellationToken);
    }
}

/// <summary>Between the hospital's currency, in which invoices and all sums are kept, and what a patient hands over.</summary>
public static class Conversion
{
    /// <summary>What settles an amount in the other currency. Rounded up, so that nothing stays open.</summary>
    public static decimal ToSettle(decimal amount, decimal rate) => Math.Ceiling(amount * rate * 100) / 100;

    /// <summary>What an amount in the other currency pays of a balance.</summary>
    public static decimal Pays(decimal currencyAmount, decimal rate, decimal balance) =>
        currencyAmount == ToSettle(balance, rate) ? balance : Math.Min(balance, Math.Round(currencyAmount / rate, 2, MidpointRounding.AwayFromZero));

    /// <summary>
    /// What goes back of a payment in the currency it was made in, at the rate it was made at. The parts of a payment that is given
    /// back bit by bit add up to exactly what was handed over.
    /// </summary>
    /// <param name="leftAfter">What is left of the payment after this, in the hospital's currency.</param>
    public static decimal GivesBack(decimal paid, decimal currencyPaid, decimal currencyLeft, decimal leftAfter) =>
        Math.Max(0, currencyLeft - Math.Round(currencyPaid * leftAfter / paid, 2, MidpointRounding.AwayFromZero));

    /// <summary>The rate that counts on a day; null when nobody has entered one for it.</summary>
    internal static async Task<decimal?> GetRateAsync(this HospitalDbContext dbContext, string own, string currency, DateOnly day, CancellationToken cancellationToken) =>
        await dbContext.ExchangeRates.Where(r => r.BaseCurrency == own && r.Currency == currency && r.Day == day)
            .OrderByDescending(r => r.Id).Select(r => (decimal?)r.Rate).FirstOrDefaultAsync(cancellationToken);
}
