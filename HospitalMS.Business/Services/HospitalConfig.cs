using HospitalMS.Business.Models;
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
/// What an Admin chose on the Settings page, for the whole application: the clock, the hospital's details and the
/// rules for appointments. The API and the web app are separate programs, so each of them looks again after
/// <see cref="Interval"/>. A request keeps what it started with.
/// </summary>
public sealed class HospitalConfig
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _turn = new(1);
    private long _nextRead; // 0: not read yet
    private readonly AppointmentPolicy _policyDefault;
    private volatile HospitalClock _clock;
    private volatile HospitalIdentity _identity = HospitalIdentity.Default;
    private volatile AppointmentPolicy _policy;

    public HospitalConfig(IConfiguration configuration, IServiceScopeFactory scopes, SchedulingOptions scheduling, ILogger<HospitalConfig> logger)
    {
        (_scopes, _logger) = (scopes, logger);
        _clock = ServerDefault = HospitalClock.FromConfiguration(configuration, m => logger.LogError("{Problem}", m));
        _policy = _policyDefault = AppointmentPolicy.Default with { SlotMinutes = scheduling.DefaultSlotMinutes };
    }

    /// <summary>What counts while no Admin has chosen a zone.</summary>
    public HospitalClock ServerDefault { get; }

    public HospitalClock Clock => _clock;
    public HospitalIdentity Identity => _identity;
    public AppointmentPolicy Policy => _policy;

    /// <summary>Call after a change, so that this program does not wait until it looks again.</summary>
    public async Task RefreshAsync()
    {
        await _turn.WaitAsync();
        try { await ReadAsync(); }
        finally { _turn.Release(); }
    }

    /// <summary>For every request, and for work outside of requests.</summary>
    public async Task RefreshIfDueAsync()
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
            var dbContext = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
            var settings = await dbContext.HospitalSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value);
            _policy = HospitalSettingsService.ReadPolicy(settings, _policyDefault);
            UseClock(ReadZone(settings.GetValueOrDefault(HospitalSetting.TimeZone)), _clock.DateFormat, _clock.TimeFormat);

            var profile = await dbContext.HospitalProfiles.AsNoTracking().OrderByDescending(p => p.Id).FirstOrDefaultAsync();
            _identity = HospitalIdentity.From(profile);
            UseClock(_clock.Zone, profile?.DateFormat, profile?.TimeFormat);
        }
        catch (Exception ex)
        {
            // For example a web app that is updated before the API has made the tables.
            _logger.LogWarning(ex, "The settings could not be read. The last known ones stay in use, with times in {Current}.", _clock.ZoneName);
        }
        finally
        {
            Interlocked.Exchange(ref _nextRead, Environment.TickCount64 + (long)Interval.TotalMilliseconds);
        }
    }

    private TimeZoneInfo ReadZone(string? id)
    {
        if (string.IsNullOrEmpty(id)) return ServerDefault.Zone;
        if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone)) return zone;
        _logger.LogError("The saved time zone '{Zone}' is not known on this server. Times stay in {Current}.", id, _clock.ZoneName);
        return _clock.Zone;
    }

    private void UseClock(TimeZoneInfo zone, string? dateFormat, string? timeFormat)
    {
        var clock = new HospitalClock(zone, dateFormat: dateFormat, timeFormat: timeFormat);
        if ((clock.Zone.Id, clock.DateFormat, clock.TimeFormat) != (_clock.Zone.Id, _clock.DateFormat, _clock.TimeFormat)) _clock = clock;
    }

    internal static async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        // Only pages and API calls use the settings; health checks and files need no database.
        if (context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>() is not null)
            await context.RequestServices.GetRequiredService<HospitalConfig>().RefreshIfDueAsync();
        await next(context);
    }
}

public static class HospitalConfigExtensions
{
    /// <summary>Goes after routing.</summary>
    public static IApplicationBuilder UseHospitalConfig(this IApplicationBuilder app) => app.Use(HospitalConfig.InvokeAsync);
}
