using System.ComponentModel.DataAnnotations;
using HospitalMS.Business.Models;

namespace HospitalMS.Web.Models;

/// <summary>What the edit form posts. Appointments are stored as a start and a length; people enter a start and an end.</summary>
public class AppointmentForm : IValidatableObject
{
    private const int MinMinutes = 5;
    private const int MaxMinutes = 480;

    [Required(ErrorMessage = "Enter a start time.")]
    public DateTime? StartsAtUtc { get; set; }

    [Required(ErrorMessage = "Enter an end time.")]
    public DateTime? EndsAtUtc { get; set; }

    [Required]
    public string Type { get; set; } = "General";
    public string? Reason { get; set; }
    public string? Notes { get; set; }

    protected int DurationMinutes => (int)(EndsAtUtc!.Value - StartsAtUtc!.Value).TotalMinutes;

    public UpdateAppointmentRequest ToUpdateRequest() => new(StartsAtUtc!.Value, DurationMinutes, Type, Reason, Notes);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartsAtUtc is null || EndsAtUtc is null) yield break;

        if (EndsAtUtc <= StartsAtUtc)
            yield return new ValidationResult("The end time must be after the start time.", [nameof(EndsAtUtc)]);
        else if (DurationMinutes is < MinMinutes or > MaxMinutes)
            yield return new ValidationResult("An appointment must last between 5 minutes and 8 hours.", [nameof(EndsAtUtc)]);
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

    public CreateAppointmentRequest ToRequest() => new(
        PatientId!.Value, DoctorUserId!.Value, StartsAtUtc!.Value, DurationMinutes, Type, Reason, Notes);
}
