using HospitalMS.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace HospitalMS.Business.Services;

/// <summary>Two active appointments that use the same doctor or the same patient at the same time.</summary>
public sealed record AppointmentOverlap(
    string SharedBy, Guid FirstId, DateTime FirstStartUtc, int FirstMinutes,
    Guid SecondId, DateTime SecondStartUtc, int SecondMinutes, string DoctorName, string PatientName, bool IsUpcoming);

public sealed record InvalidAppointmentDuration(Guid Id, DateTime ScheduledAtUtc, int DurationMinutes, string Status, bool IsUpcoming);

/// <param name="Ready">Nothing upcoming stands in the way of the constraint.</param>
public sealed record AppointmentOverlapReport(
    bool Supported, bool Ready, bool ConstraintActive, bool ExtensionAvailable, bool ExtensionInstalled,
    int UpcomingOverlaps, int PastOverlaps, int UpcomingInvalidDurations, int PastInvalidDurations,
    IReadOnlyList<AppointmentOverlap> Overlaps, IReadOnlyList<InvalidAppointmentDuration> InvalidDurations);

/// <summary>
/// A second line of defence behind <see cref="AppointmentScheduler"/>: PostgreSQL itself refuses two active
/// appointments for one doctor, or for one patient, at the same time. It is off until an administrator has
/// read the report and sets <c>Scheduling:OverlapConstraint</c>. It never changes or removes an appointment,
/// and when it cannot be added the application starts without it. See DEPLOYMENT.md.
/// </summary>
public sealed class AppointmentOverlapGuard(HospitalDbContext dbContext, ILogger<AppointmentOverlapGuard> logger)
{
    public const string Setting = "Scheduling:OverlapConstraint";
    public const string DoctorConstraint = "EX_Appointments_Doctor_NoOverlap";
    public const string PatientConstraint = "EX_Appointments_Patient_NoOverlap";
    private const int MaxListed = 200;

    // Upcoming ones first: only they have to be sorted out before the constraint can be added.
    private const string OverlapsSql = """
        SELECT CASE WHEN a."DoctorUserId" = b."DoctorUserId" AND a."PatientId" = b."PatientId" THEN 'Doctor and patient'
                    WHEN a."DoctorUserId" = b."DoctorUserId" THEN 'Doctor' ELSE 'Patient' END AS "SharedBy",
               a."Id" AS "FirstId", a."ScheduledAtUtc" AS "FirstStartUtc", a."DurationMinutes" AS "FirstMinutes",
               b."Id" AS "SecondId", b."ScheduledAtUtc" AS "SecondStartUtc", b."DurationMinutes" AS "SecondMinutes",
               COALESCE(NULLIF(TRIM(CONCAT(d."FirstName", ' ', d."LastName")), ''), d."Username") AS "DoctorName",
               CONCAT(p."FirstName", ' ', p."LastName") AS "PatientName",
               b."ScheduledAtUtc" >= date_trunc('day', now(), 'UTC') AS "IsUpcoming"
        FROM "Appointments" a
        JOIN "Appointments" b ON (a."DoctorUserId" = b."DoctorUserId" OR a."PatientId" = b."PatientId")
            AND (a."ScheduledAtUtc", a."Id") < (b."ScheduledAtUtc", b."Id")
            AND b."ScheduledAtUtc" < a."ScheduledAtUtc" + make_interval(mins => a."DurationMinutes")
        JOIN "Users" d ON d."Id" = b."DoctorUserId"
        JOIN "Patients" p ON p."Id" = b."PatientId"
        WHERE a."Status" NOT IN ('Cancelled', 'NoShow') AND b."Status" NOT IN ('Cancelled', 'NoShow')
          AND a."DurationMinutes" > 0 AND b."DurationMinutes" > 0
        """;

    private const string InvalidDurationsSql = """
        SELECT "Id", "ScheduledAtUtc", "DurationMinutes", "Status", "ScheduledAtUtc" >= date_trunc('day', now(), 'UTC') AS "IsUpcoming"
        FROM "Appointments" WHERE "DurationMinutes" < 5 OR "DurationMinutes" > 480
        """;

    /// <summary>Reads only.</summary>
    public async Task<AppointmentOverlapReport> GetReportAsync(CancellationToken cancellationToken = default)
    {
        if (!dbContext.Database.IsRelational())
            return new AppointmentOverlapReport(false, false, false, false, false, 0, 0, 0, 0, [], []);

        var overlaps = dbContext.Database.SqlQueryRaw<AppointmentOverlap>(OverlapsSql);
        var invalid = dbContext.Database.SqlQueryRaw<InvalidAppointmentDuration>(InvalidDurationsSql);

        var upcomingOverlaps = await overlaps.CountAsync(o => o.IsUpcoming, cancellationToken);
        var allOverlaps = await overlaps.CountAsync(cancellationToken);
        var upcomingInvalid = await invalid.CountAsync(i => i.IsUpcoming, cancellationToken);
        var allInvalid = await invalid.CountAsync(cancellationToken);
        var available = await ExistsAsync("SELECT 1 FROM pg_available_extensions WHERE name = 'btree_gist'", cancellationToken);
        var installed = await ExistsAsync("SELECT 1 FROM pg_extension WHERE extname = 'btree_gist'", cancellationToken);

        return new AppointmentOverlapReport(
            Supported: true,
            Ready: upcomingOverlaps == 0 && upcomingInvalid == 0 && (available || installed),
            ConstraintActive: await IsActiveAsync(cancellationToken),
            available, installed,
            upcomingOverlaps, allOverlaps - upcomingOverlaps, upcomingInvalid, allInvalid - upcomingInvalid,
            await overlaps.OrderByDescending(o => o.IsUpcoming).ThenByDescending(o => o.SecondStartUtc).Take(MaxListed).ToListAsync(cancellationToken),
            await invalid.OrderByDescending(i => i.IsUpcoming).ThenByDescending(i => i.ScheduledAtUtc).Take(MaxListed).ToListAsync(cancellationToken));
    }

    /// <summary>
    /// Adds the constraint for appointments from today on. Older overlaps are history: they are kept, and
    /// do not stand in the way. Returns whether the constraint is there now; never throws for the database's reasons.
    /// </summary>
    public async Task<bool> TryEnableAsync(CancellationToken cancellationToken = default)
    {
        if (!dbContext.Database.IsRelational()) return false;
        try
        {
            if (await IsActiveAsync(cancellationToken)) return true;

            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            // Wait briefly for running bookings instead of blocking the ones behind us.
            await dbContext.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '5s'", cancellationToken);
            await dbContext.Database.ExecuteSqlRawAsync("CREATE EXTENSION IF NOT EXISTS btree_gist", cancellationToken);

            var from = DateTime.UtcNow.Date.ToString("yyyy-MM-dd");
            await AddAsync(DoctorConstraint, "DoctorUserId");
            await AddAsync(PatientConstraint, "PatientId");
            await transaction.CommitAsync(cancellationToken);

            logger.LogInformation("PostgreSQL now refuses overlapping appointments from {From} on.", from);
            return true;

            // Only fixed names and a date go into this statement; PostgreSQL takes no parameters here.
            Task AddAsync(string name, string column) => dbContext.Database.ExecuteSqlRawAsync($"""
                ALTER TABLE "Appointments" ADD CONSTRAINT "{name}" EXCLUDE USING gist (
                    "{column}" WITH =,
                    tsrange("ScheduledAtUtc" AT TIME ZONE 'UTC',
                            ("ScheduledAtUtc" AT TIME ZONE 'UTC') + make_interval(mins => "DurationMinutes")) WITH &&)
                WHERE ("Status" NOT IN ('Cancelled', 'NoShow') AND "ScheduledAtUtc" >= '{from} 00:00:00+00')
                """, cancellationToken);
        }
        catch (PostgresException ex)
        {
            // The details name the rows that overlap, so only the kind of problem is logged.
            logger.LogError(
                "The constraint against overlapping appointments was not added ({SqlState}: {Problem}). The application's own check stays in place. Open the overlap report to see what has to be sorted out first.",
                ex.SqlState, ex.MessageText);
            return false;
        }
    }

    private async Task<bool> IsActiveAsync(CancellationToken cancellationToken) =>
        await dbContext.Database.SqlQuery<int>(
            $"SELECT count(*)::int AS \"Value\" FROM pg_constraint WHERE conname IN ({DoctorConstraint}, {PatientConstraint}) AND convalidated")
            .SingleAsync(cancellationToken) == 2;

    private async Task<bool> ExistsAsync(string sql, CancellationToken cancellationToken) =>
        await dbContext.Database.SqlQueryRaw<bool>($"SELECT EXISTS ({sql}) AS \"Value\"").SingleAsync(cancellationToken);
}

public static class OverlapConstraintStartup
{
    public static async Task EnableOverlapConstraintIfConfiguredAsync(this IServiceProvider services, IConfiguration configuration)
    {
        if (!configuration.GetValue(AppointmentOverlapGuard.Setting, false)) return;
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppointmentOverlapGuard>().TryEnableAsync();
    }
}
