using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HospitalMS.Business.Services;

/// <summary>
/// The hospital's clock for the whole application. The API and the web app are separate programs, so each of them
/// looks again after <see cref="Interval"/> which zone an Admin saved. A request keeps the clock it started with.
/// </summary>
public sealed class HospitalTimeZone
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _turn = new(1);
    private long _nextRead; // 0: not read yet
    private volatile HospitalClock _clock;

    public HospitalTimeZone(IConfiguration configuration, IServiceScopeFactory scopes, ILogger<HospitalTimeZone> logger)
    {
        (_scopes, _logger) = (scopes, logger);
        _clock = ServerDefault = HospitalClock.FromConfiguration(configuration, m => logger.LogError("{Problem}", m));
    }

    /// <summary>What counts while no Admin has chosen a zone.</summary>
    public HospitalClock ServerDefault { get; }

    public HospitalClock Clock => _clock;

    /// <summary>Call after a change, so that this program does not wait until it looks again.</summary>
    public async Task RefreshAsync()
    {
        await _turn.WaitAsync();
        try { await ReadAsync(); }
        finally { _turn.Release(); }
    }

    private async Task RefreshIfDueAsync()
    {
        var next = Interlocked.Read(ref _nextRead);
        if (next != 0 && Environment.TickCount64 < next) return;
        // One request looks; the others go on with what is known, except at the very start.
        if (!await _turn.WaitAsync(next == 0 ? Timeout.Infinite : 0)) return;
        try
        {
            if (Interlocked.Read(ref _nextRead) == next) await ReadAsync();
        }
        finally { _turn.Release(); }
    }

    private async Task ReadAsync()
    {
        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            var id = await scope.ServiceProvider.GetRequiredService<HospitalDbContext>().HospitalSettings.AsNoTracking()
                .Where(s => s.Key == HospitalSetting.TimeZone).Select(s => s.Value).FirstOrDefaultAsync();
            if (string.IsNullOrEmpty(id)) _clock = ServerDefault;
            else if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone))
            {
                if (zone.Id != _clock.Zone.Id) _clock = new HospitalClock(zone);
            }
            else _logger.LogError("The saved time zone '{Zone}' is not known on this server. Times stay in {Current}.", id, _clock.ZoneName);
        }
        catch (Exception ex)
        {
            // For example a web app that is updated before the API has made the table. The last known zone goes on.
            _logger.LogWarning(ex, "The time zone could not be read. Times stay in {Current}.", _clock.ZoneName);
        }
        finally
        {
            Interlocked.Exchange(ref _nextRead, Environment.TickCount64 + (long)Interval.TotalMilliseconds);
        }
    }

    internal static async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        // Only pages and API calls use the clock; health checks and files need no database.
        if (context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>() is not null)
            await context.RequestServices.GetRequiredService<HospitalTimeZone>().RefreshIfDueAsync();
        await next(context);
    }
}

public static class HospitalTimeZoneExtensions
{
    /// <summary>Goes after routing.</summary>
    public static IApplicationBuilder UseHospitalTimeZone(this IApplicationBuilder app) => app.Use(HospitalTimeZone.InvokeAsync);
}
