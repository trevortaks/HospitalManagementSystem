using HospitalMS.Business.Models;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Web.Models;

/// <summary>What the appointments list is narrowed to; the dates are days in the hospital.</summary>
public sealed record AppointmentFilter(
    Guid? PatientId = null, Guid? DoctorUserId = null, string? Status = null, DateOnly? From = null, DateOnly? To = null, string? Text = null);

public sealed record AppointmentListViewModel(
    PagedResult<AppointmentResponse> Page, AppointmentFilter Filter, IReadOnlyList<StaffMember> Doctors);

public sealed record AppointmentDetailsViewModel(
    AppointmentResponse Appointment, IReadOnlyList<AppointmentStatusChangeResponse> History);

public sealed record CalendarDay(DateOnly Date, IReadOnlyList<AppointmentResponse> Appointments, DoctorDayResponse? Doctor);

/// <summary>Appointments by day, week or month. Free and unavailable times are shown once a doctor is chosen.</summary>
public sealed class CalendarViewModel
{
    public const string Day = "day", Week = "week", Month = "month";

    public required string View { get; init; }
    public required DateOnly Date { get; init; }
    public required DateOnly Today { get; init; }
    public Guid? DoctorUserId { get; init; }
    public string? Status { get; init; }
    public required IReadOnlyList<StaffMember> Doctors { get; init; }
    public required IReadOnlyList<CalendarDay> Days { get; init; }

    public DateOnly Previous => Move(-1);
    public DateOnly Next => Move(1);
    private DateOnly Move(int by) => View switch { Day => Date.AddDays(by), Week => Date.AddDays(7 * by), _ => Date.AddMonths(by) };

    public string Heading => View switch
    {
        Day => Date.ToString("dddd, d MMMM yyyy"),
        Week => $"{Days[0].Date:d MMM} – {Days[^1].Date:d MMM yyyy}",
        _ => Date.ToString("MMMM yyyy")
    };

    /// <summary>The days a view shows. Weeks begin on Monday, and a month is filled up to whole weeks.</summary>
    public static (DateOnly From, DateOnly To) Range(string view, DateOnly date)
    {
        static DateOnly Monday(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));
        if (view == Day) return (date, date);
        if (view == Week) return (Monday(date), Monday(date).AddDays(6));
        var first = new DateOnly(date.Year, date.Month, 1);
        return (Monday(first), Monday(first.AddMonths(1).AddDays(-1)).AddDays(6));
    }

    /// <summary>Cancelled and missed appointments leave their time free, so they show only when asked for.</summary>
    public static bool Shows(string? status, AppointmentResponse a) => string.IsNullOrEmpty(status)
        ? a.Status is not (AppointmentStatus.Cancelled or AppointmentStatus.NoShow)
        : a.Status == status;
}
