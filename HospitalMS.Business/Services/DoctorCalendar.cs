using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Business.Services;

/// <summary>From (included) to (not included), in UTC or in minutes of a day.</summary>
public readonly record struct Interval<T>(T Start, T End) where T : IComparable<T>
{
    public bool Contains(Interval<T> other) => Start.CompareTo(other.Start) <= 0 && other.End.CompareTo(End) <= 0;
    public bool Overlaps(Interval<T> other) => Start.CompareTo(other.End) < 0 && other.Start.CompareTo(End) < 0;
}

/// <summary>Why a doctor cannot be booked at a time.</summary>
public enum AwayReason { None, OutsideHours, TimeOff, Leave }

/// <summary>One day of a doctor: when they work, in minutes after midnight, hospital time.</summary>
/// <param name="HasHours">False when nobody set hours for this day, so any time can be booked.</param>
/// <param name="Work">Working time without breaks and time off.</param>
/// <param name="Away">Why nothing is left of the day, when that is so.</param>
public sealed record DoctorDay(DateOnly Date, bool HasHours, int SlotMinutes, IReadOnlyList<Interval<int>> Work, AwayReason Away);

/// <summary>
/// Everything that decides when one doctor works: weekly hours, breaks, date changes and approved leave.
/// It reads no database, so every rule about availability is here and can be tested alone.
/// </summary>
public sealed class DoctorCalendar(
    HospitalClock clock,
    int defaultSlotMinutes,
    IReadOnlyList<DoctorSchedule> schedules,
    IReadOnlyList<DoctorDateChange> changes,
    IReadOnlyList<Interval<DateOnly>> leave)
{
    private static readonly Interval<int> WholeDay = new(0, DoctorSchedulePeriod.EndOfDay);

    public DoctorDay Day(DateOnly date)
    {
        var schedule = schedules.FirstOrDefault(s => s.Covers(date));
        var today = changes.Where(c => c.StartDate <= date && date <= c.EndDate).ToList();
        var otherHours = today.Where(c => c.Kind == DateChangeKind.OtherHours).Select(Minutes).ToList();

        // Hours for this date replace the weekly ones, breaks included.
        IReadOnlyList<Interval<int>> work;
        if (otherHours.Count > 0)
            work = Merge(otherHours);
        else if (schedule is not null)
            work = Subtract(Merge(Periods(schedule, date, SchedulePeriodKind.Work)), Periods(schedule, date, SchedulePeriodKind.Break));
        else
            work = [WholeDay];

        var away = work.Count == 0 ? AwayReason.OutsideHours : AwayReason.None;

        var timeOff = today.Where(c => c.Kind == DateChangeKind.Unavailable).Select(Minutes).ToList();
        if (work.Count > 0 && timeOff.Count > 0)
        {
            work = Subtract(work, timeOff);
            if (work.Count == 0) away = AwayReason.TimeOff;
        }
        if (IsOnLeave(date))
        {
            work = [];
            away = AwayReason.Leave;
        }

        return new DoctorDay(date, schedule is not null || otherHours.Count > 0, schedule?.SlotMinutes ?? defaultSlotMinutes, work, away);
    }

    /// <summary>Whether the doctor works during this whole time. It may run past midnight.</summary>
    public AwayReason Check(DateTime startUtc, DateTime endUtc)
    {
        var wanted = new Interval<DateTime>(startUtc, endUtc);
        var first = clock.LocalDate(startUtc);
        var last = clock.LocalDate(endUtc.AddTicks(-1));

        var work = new List<Interval<DateTime>>();
        for (var date = first; date <= last; date = date.AddDays(1))
            work.AddRange(WorkUtc(Day(date)));
        if (Merge(work).Any(w => w.Contains(wanted))) return AwayReason.None;

        for (var date = first; date <= last; date = date.AddDays(1))
            if (IsOnLeave(date)) return AwayReason.Leave;
        return changes.Any(c => c.Kind == DateChangeKind.Unavailable && IsTimeOffDuring(c, wanted, first, last))
            ? AwayReason.TimeOff
            : AwayReason.OutsideHours;
    }

    /// <summary>The working time of a day as moments. A day on which the clocks change has 23 or 25 hours.</summary>
    public IEnumerable<Interval<DateTime>> WorkUtc(DoctorDay day) => day.Work
        .Select(w => new Interval<DateTime>(clock.AtMinute(day.Date, w.Start), clock.AtMinute(day.Date, w.End)))
        .Where(w => w.Start < w.End);

    private bool IsOnLeave(DateOnly date) => leave.Any(l => l.Start <= date && date <= l.End);

    private bool IsTimeOffDuring(DoctorDateChange change, Interval<DateTime> wanted, DateOnly first, DateOnly last)
    {
        for (var date = first; date <= last; date = date.AddDays(1))
        {
            if (date < change.StartDate || date > change.EndDate) continue;
            var minutes = Minutes(change);
            if (new Interval<DateTime>(clock.AtMinute(date, minutes.Start), clock.AtMinute(date, minutes.End)).Overlaps(wanted)) return true;
        }
        return false;
    }

    private static Interval<int> Minutes(DoctorDateChange change) =>
        new(change.StartMinute ?? 0, change.EndMinute ?? DoctorSchedulePeriod.EndOfDay);

    private static IEnumerable<Interval<int>> Periods(DoctorSchedule schedule, DateOnly date, string kind) => schedule.Periods
        .Where(p => p.DayOfWeek == date.DayOfWeek && p.Kind == kind)
        .Select(p => new Interval<int>(p.StartMinute, p.EndMinute));

    /// <summary>In order, with those that touch or overlap joined.</summary>
    public static IReadOnlyList<Interval<T>> Merge<T>(IEnumerable<Interval<T>> spans) where T : IComparable<T>
    {
        var merged = new List<Interval<T>>();
        foreach (var span in spans.OrderBy(s => s.Start))
        {
            if (merged.Count > 0 && span.Start.CompareTo(merged[^1].End) <= 0)
            {
                if (span.End.CompareTo(merged[^1].End) > 0) merged[^1] = new Interval<T>(merged[^1].Start, span.End);
            }
            else
            {
                merged.Add(span);
            }
        }
        return merged;
    }

    public static IReadOnlyList<Interval<T>> Subtract<T>(IEnumerable<Interval<T>> from, IEnumerable<Interval<T>> remove) where T : IComparable<T>
    {
        var left = from.ToList();
        foreach (var gap in remove)
        {
            left = left.SelectMany(s => !s.Overlaps(gap)
                ? [s]
                : new[] { new Interval<T>(s.Start, gap.Start), new Interval<T>(gap.End, s.End) }.Where(p => p.Start.CompareTo(p.End) < 0))
                .ToList();
        }
        return left;
    }
}
