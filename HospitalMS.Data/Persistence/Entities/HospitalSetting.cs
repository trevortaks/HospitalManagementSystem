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

    public const string PatientNumberPrefix = "Patients.NumberPrefix";

    public const string ManagerApprovalLimit = "Finance.ManagerApprovalLimit";
    public const string AllowOwnApproval = "Finance.AllowOwnApproval";
    public const string RefundOwnCash = "Finance.RefundOwnCash";
    public const string CashNeedsShift = "Finance.CashNeedsShift";
    public const string DebtDays = "Finance.DebtDays";
    public const string DebtFromDueDate = "Finance.DebtFromDueDate";
    public const string PaymentMethods = "Finance.PaymentMethods";

    public const string MessagesByEmail = "Messages.Email";
    public const string MessagesBySms = "Messages.Sms";
    public const string ReminderHours = "Messages.ReminderHours";

    public required string Key { get; set; }
    public string? Value { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public Guid UpdatedByUserId { get; set; }
    public User? UpdatedByUser { get; set; }
}
