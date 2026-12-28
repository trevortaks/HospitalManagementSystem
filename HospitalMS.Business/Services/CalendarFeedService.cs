using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public sealed class CalendarFeedService(HospitalDbContext dbContext, IAppointmentService appointmentService) : ICalendarFeedService
{
    private const int TokenBytes = 32;
    private const int PastDays = 30;

    public Task<bool> IsEnabledAsync(Guid doctorUserId, CancellationToken cancellationToken = default) =>
        dbContext.Users.AnyAsync(u => u.Id == doctorUserId && u.CalendarFeedTokenHash != null, cancellationToken);

    public async Task<string> CreateTokenAsync(Guid doctorUserId, CancellationToken cancellationToken = default)
    {
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));
        await SetHashAsync(doctorUserId, Hash(token), cancellationToken);
        return token;
    }

    public Task DisableAsync(Guid doctorUserId, CancellationToken cancellationToken = default) =>
        SetHashAsync(doctorUserId, null, cancellationToken);

    public async Task<string?> GetFeedAsync(string token, CancellationToken cancellationToken = default)
    {
        var hash = Hash(token);
        var doctorId = await dbContext.Users
            .Where(u => u.CalendarFeedTokenHash == hash && u.IsActive && u.Role == UserRoles.Doctor)
            .Select(u => (Guid?)u.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (doctorId is null) return null;

        var appointments = await appointmentService.GetAllAsync(
            doctorUserId: doctorId, fromUtc: DateTime.UtcNow.AddDays(-PastDays), cancellationToken: cancellationToken);
        return AppointmentCalendar.ToFeed(appointments.Where(a => a.Status != AppointmentStatus.Cancelled));
    }

    private async Task SetHashAsync(Guid userId, string? hash, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.FindAsync([userId], cancellationToken)
            ?? throw new KeyNotFoundException($"User '{userId}' was not found.");
        user.CalendarFeedTokenHash = hash;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    // The token is random and long, so a plain hash is enough: there is nothing to guess.
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
