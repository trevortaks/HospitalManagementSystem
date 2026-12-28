using System.ComponentModel.DataAnnotations;
using HospitalMS.Business.Models;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Web.Models;

public sealed class PeriodForm
{
    public DayOfWeek DayOfWeek { get; set; }
    public string Kind { get; set; } = SchedulePeriodKind.Work;
    public TimeOnly? Start { get; set; }
    public TimeOnly? End { get; set; }
}

/// <summary>The weekly hours of a doctor, as the form posts them. The rules are in the API.</summary>
public sealed class ScheduleForm : IValidatableObject
{
    public static readonly DayOfWeek[] Week =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];

    [Required(ErrorMessage = "Enter the first day.")]
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }

    [Range(5, 240, ErrorMessage = "Choose a slot length between 5 and 240 minutes.")]
    public int SlotMinutes { get; set; } = 30;
    public bool IsActive { get; set; } = true;
    public uint? Version { get; set; }
    public List<PeriodForm> Periods { get; set; } = [];

    public static ScheduleForm From(DoctorScheduleResponse s) => new()
    {
        EffectiveFrom = s.EffectiveFrom, EffectiveTo = s.EffectiveTo, SlotMinutes = s.SlotMinutes, IsActive = s.IsActive, Version = s.Version,
        Periods = [.. s.Periods.Select(p => new PeriodForm { DayOfWeek = p.DayOfWeek, Kind = p.Kind, Start = p.Start, End = p.End })]
    };

    public SaveDoctorScheduleRequest ToRequest() => new(
        EffectiveFrom!.Value, EffectiveTo, SlotMinutes, IsActive,
        [.. Filled.Select(p => new SchedulePeriodModel(p.DayOfWeek, p.Start!.Value, p.End!.Value, p.Kind))], Version);

    /// <summary>A line that was added and left empty means nothing.</summary>
    private IEnumerable<PeriodForm> Filled => Periods.Where(p => p.Start is not null || p.End is not null);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
        Filled.Where(p => p.Start is null || p.End is null).Select(p => p.DayOfWeek).Distinct()
            .Select(day => new ValidationResult($"{day}: enter both a start and an end, or remove the line."));
}

public sealed record DoctorSchedulePage(
    DoctorScheduleOverview Overview, IReadOnlyList<DoctorDayResponse> Week, DateOnly Monday, IReadOnlyList<AffectedAppointment> Affected,
    bool CanEditHours, bool CanEditDates);

public sealed record ScheduleEditPage(Guid DoctorUserId, Guid? ScheduleId, string DoctorName, ScheduleForm Form);

public sealed record SchedulesPage(IReadOnlyList<DoctorScheduleSummary> Doctors, bool ShowAffected);
