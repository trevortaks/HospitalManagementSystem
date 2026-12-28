using System.ComponentModel.DataAnnotations;
using HospitalMS.Business;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;

namespace HospitalMS.Web.Models;

/// <summary>What the edit form posts. Appointments are stored as a start and a length; people enter a start and an end, in hospital time.</summary>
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

    protected int DurationMinutes(HospitalTime time) =>
        (int)(time.ToUtc(EndsAt!.Value) - time.ToUtc(StartsAt!.Value)).TotalMinutes;

    public UpdateAppointmentRequest ToUpdateRequest(HospitalTime time) =>
        new(time.ToUtc(StartsAt!.Value), DurationMinutes(time), Type, Reason, Notes);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartsAt is null || EndsAt is null) yield break;

        if (EndsAt <= StartsAt)
            yield return new ValidationResult("The end time must be after the start time.", [nameof(EndsAt)]);
        else if ((EndsAt - StartsAt).Value.TotalMinutes is < AppointmentBooking.MinMinutes or > AppointmentBooking.MaxMinutes)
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

    public CreateAppointmentRequest ToRequest(HospitalTime time) => new(
        PatientId!.Value, DoctorUserId!.Value, time.ToUtc(StartsAt!.Value), DurationMinutes(time), Type, Reason, Notes);
}
