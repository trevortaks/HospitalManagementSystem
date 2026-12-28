using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public interface IHospitalSettingsService
{
    Task<TimeZoneSettingResponse> GetTimeZoneAsync(CancellationToken cancellationToken = default);
    Task<TimeZoneSettingResponse> SetTimeZoneAsync(UpdateTimeZoneRequest request, CancellationToken cancellationToken = default);
}

public sealed class HospitalSettingsService(
    HospitalDbContext dbContext, HospitalTimeZone timeZone, ICurrentUser currentUser) : IHospitalSettingsService
{
    public async Task<TimeZoneSettingResponse> GetTimeZoneAsync(CancellationToken cancellationToken = default)
    {
        var saved = await dbContext.HospitalSettings.AsNoTracking().Where(s => s.Key == HospitalSetting.TimeZone)
            .Select(s => new { s.Value, s.UpdatedAtUtc, s.UpdatedByUser!.Username, s.UpdatedByUser.FirstName, s.UpdatedByUser.LastName })
            .FirstOrDefaultAsync(cancellationToken);
        var name = $"{saved?.FirstName} {saved?.LastName}".Trim();
        return new(timeZone.Clock.ZoneName, saved?.Value, timeZone.ServerDefault.ZoneName,
            saved?.UpdatedAtUtc, name.Length > 0 ? name : saved?.Username);
    }

    /// <summary>Changes how times are shown and read. Appointments keep their moment; no other record is changed.</summary>
    public async Task<TimeZoneSettingResponse> SetTimeZoneAsync(UpdateTimeZoneRequest request, CancellationToken cancellationToken = default)
    {
        var zone = string.IsNullOrWhiteSpace(request.TimeZone) ? null : request.TimeZone.Trim();
        var previous = string.IsNullOrWhiteSpace(request.Previous) ? null : request.Previous.Trim();
        if (zone is not null && HospitalClock.Zones().All(z => z.Id != zone))
            throw new ArgumentException("Choose a time zone from the list.");

        await using (var transaction = await dbContext.BeginLockedAsync([$"setting:{HospitalSetting.TimeZone}"], cancellationToken))
        {
            var setting = await dbContext.HospitalSettings.FindAsync([HospitalSetting.TimeZone], cancellationToken);
            if (setting?.Value != previous)
                throw new InvalidOperationException("Someone else changed the time zone in the meantime. Reload the page to see it.");
            if (setting?.Value != zone)
            {
                if (setting is null) dbContext.Add(setting = new HospitalSetting { Key = HospitalSetting.TimeZone });
                (setting.Value, setting.UpdatedAtUtc, setting.UpdatedByUserId) = (zone, timeZone.Clock.UtcNow, currentUser.Id);
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        }

        await timeZone.RefreshAsync();
        return await GetTimeZoneAsync(cancellationToken);
    }
}
