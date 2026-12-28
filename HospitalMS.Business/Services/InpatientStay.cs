using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>What the services for inpatients have in common.</summary>
internal static class InpatientStay
{
    /// <summary>Everything that changes a stay takes this lock, so that a patient cannot be in two beds or leave twice.</summary>
    public static string Key(Guid patientId) => $"inpatient:{patientId}";
    public static string BedKey(Guid bedId) => $"bed:{bedId}";

    /// <summary>A stay is charged by the night: how often the clock passed midnight in the hospital's time.</summary>
    public static int Nights(HospitalClock clock, DateTime fromUtc, DateTime untilUtc) =>
        Math.Max(0, clock.LocalDate(untilUtc).DayNumber - clock.LocalDate(fromUtc).DayNumber);

    /// <summary>
    /// Puts the nights that are not charged yet on the draft invoice, at the price of the ward where the patient was at
    /// midnight. A stay without a night counts as one. Call it with the lock of the stay.
    /// </summary>
    public static async Task ChargeNightsAsync(
        this HospitalDbContext dbContext, Admission admission, HospitalClock clock, Guid userId, CancellationToken cancellationToken)
    {
        if (!await dbContext.AutomaticPrices.AnyAsync(p => p.Source == ChargeSource.Accommodation, cancellationToken)) return;

        var now = clock.UtcNow;
        var beds = await dbContext.BedAllocations.Where(a => a.EncounterId == admission.EncounterId)
            .OrderBy(a => a.AdmittedAtUtc)
            .Select(a => new { a.Bed.Ward.WardType, a.AdmittedAtUtc, a.DischargedAtUtc }).ToListAsync(cancellationToken);
        if (beds.Count == 0) return;
        var nights = beds.GroupBy(b => b.WardType)
            .ToDictionary(g => g.Key, g => g.Sum(b => Nights(clock, b.AdmittedAtUtc, b.DischargedAtUtc ?? now)));
        if (nights.Values.Sum() == 0) nights[beds[^1].WardType] = 1;

        // Counted whatever became of them: a night that accounts took off the invoice does not come back.
        var charged = await dbContext.VisitCharges
            .Where(c => c.Source == ChargeSource.Accommodation && c.EncounterId == admission.EncounterId)
            .GroupBy(c => c.PriceKey).Select(g => new { g.Key, Nights = g.Sum(c => c.Quantity) })
            .ToDictionaryAsync(c => c.Key, c => c.Nights, cancellationToken);
        var left = nights.Values.Sum() - charged.Values.Sum();
        foreach (var (wardType, count) in nights)
        {
            var more = Math.Min(count - charged.GetValueOrDefault(wardType), left);
            if (more <= 0) continue;
            left -= more;
            await dbContext.ChargeAsync(ChargeSource.Accommodation, Guid.NewGuid(), wardType, admission.EncounterId,
                $"{wardType} ward, per night", more, userId, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken); // the next one has to find the draft
        }
    }

    /// <summary>The moments at which a dose is due, from the schedules of one prescription.</summary>
    public static IEnumerable<DateTime> DueTimes(HospitalClock clock, IEnumerable<MedicationSchedule> schedules, DateTime beforeUtc)
    {
        foreach (var schedule in schedules)
        {
            var end = schedule.UntilUtc < beforeUtc ? schedule.UntilUtc.Value : beforeUtc;
            var times = schedule.Times.Split(',').Select(t => (int)TimeOnly.ParseExact(t, "HH:mm").ToTimeSpan().TotalMinutes).ToArray();
            for (var day = clock.LocalDate(schedule.FromUtc); day <= clock.LocalDate(end); day = day.AddDays(1))
                foreach (var due in times.Select(t => clock.AtMinute(day, t)).Distinct())
                    if (due >= schedule.FromUtc && due < end) yield return due;
        }
    }

    /// <summary>Ends the times of these prescriptions; what was due before stays due.</summary>
    public static async Task EndSchedulesAsync(
        this HospitalDbContext dbContext, IQueryable<Prescription> prescriptions, DateTime now, CancellationToken cancellationToken)
    {
        var running = await dbContext.MedicationSchedules
            .Where(s => prescriptions.Any(p => p.Id == s.PrescriptionId) && (s.UntilUtc == null || s.UntilUtc > now)).ToListAsync(cancellationToken);
        foreach (var schedule in running) schedule.UntilUtc = now;
    }
}
