namespace HospitalMS.Data.Persistence.Entities;

/// <summary>
/// A setting that an Admin changes on the Settings page. Without a value, the server's configuration counts.
/// Never store secrets here: values appear in the audit trail.
/// </summary>
public sealed class HospitalSetting
{
    public const string TimeZone = "TimeZone";
    public const string AppointmentMinutes = "Appointments.DurationMinutes";
    public const string BookingHorizonDays = "Appointments.BookingHorizonDays";
    public const string CancellationNoticeHours = "Appointments.CancellationNoticeHours";
    public const string RescheduleNoticeHours = "Appointments.RescheduleNoticeHours";
    public const string SlotMinutes = "Appointments.SlotMinutes";

    public required string Key { get; set; }
    public string? Value { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public Guid UpdatedByUserId { get; set; }
    public User? UpdatedByUser { get; set; }
}
