using System.ComponentModel.DataAnnotations;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Time;

namespace HospitalMS.Web.Models;

/// <summary>
/// The times of an appointment as people enter them: a start and an end in hospital time.
/// They are stored as a start in UTC and a length.
/// </summary>
public class AppointmentForm : IValidatableObject
{
    [Required(ErrorMessage = "Enter a start time.")]
    public DateTime? StartsAt { get; set; }

    [Required(ErrorMessage = "Enter an end time.")]
    public DateTime? EndsAt { get; set; }

    [Required]
    public string Type { get; set; } = "General";
    public string? Reason { get; set; }
    public string? Notes { get; set; }

    /// <summary>The hospital's zone when the page was opened. The times were typed for that one.</summary>
    public string? Zone { get; set; }

    protected DateTime StartUtc(HospitalClock clock) => Zone is null || Zone == clock.ZoneName
        ? clock.ToUtc(StartsAt!.Value)
        : throw new ArgumentException($"The hospital's time zone changed to {clock.ZoneName} while this page was open. Check the times and save again.");

    protected int DurationMinutes => (int)(EndsAt!.Value - StartsAt!.Value).TotalMinutes;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartsAt is null || EndsAt is null) yield break;

        if (EndsAt <= StartsAt)
            yield return new ValidationResult("The end time must be after the start time.", [nameof(EndsAt)]);
        else if (DurationMinutes < SchedulingPolicy.Staff.MinMinutes || DurationMinutes > SchedulingPolicy.Staff.MaxMinutes)
            yield return new ValidationResult("An appointment must last between 5 minutes and 8 hours.", [nameof(EndsAt)]);
    }
}

public sealed class CreateAppointmentForm : AppointmentForm
{
    [Required(ErrorMessage = "Choose a patient from the search results.")]
    public Guid? PatientId { get; set; }

    [Required(ErrorMessage = "Choose a doctor from the search results.")]
    public Guid? DoctorUserId { get; set; }

    /// <summary>The text in the search boxes, posted only so it survives a validation error.</summary>
    public string? PatientSearch { get; set; }
    public string? DoctorSearch { get; set; }

    /// <exception cref="ArgumentException">The clocks skip the start, or the zone changed.</exception>
    public CreateAppointmentRequest ToRequest(HospitalClock clock) => new(
        PatientId!.Value, DoctorUserId!.Value, StartUtc(clock), DurationMinutes, Type, Reason, Notes);
}

public sealed class EditAppointmentForm : AppointmentForm
{
    [Required(ErrorMessage = "Choose a doctor from the search results.")]
    public Guid? DoctorUserId { get; set; }
    public string? DoctorSearch { get; set; }

    /// <summary>The appointment as it was when the page was opened, so that nobody's change is overwritten.</summary>
    public uint? Version { get; set; }

    /// <exception cref="ArgumentException">The clocks skip the start, or the zone changed.</exception>
    public UpdateAppointmentRequest ToRequest(HospitalClock clock) => new(
        StartUtc(clock), DurationMinutes, Type, Reason, Notes, DoctorUserId, Version);
}
