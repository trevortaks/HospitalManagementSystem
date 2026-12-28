namespace HospitalMS.Data.Persistence.Entities;

public sealed class Appointment
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Concurrency token. On PostgreSQL this maps to the system column <c>xmin</c>, so of two people who
    /// change the same appointment at once, the second is told instead of undoing the first one's work.
    /// </summary>
    public uint Version { get; set; }
    public Guid PatientId { get; set; }
    public Guid DoctorUserId { get; set; }
    public DateTime ScheduledAtUtc { get; set; }
    public int DurationMinutes { get; set; } = 30;
    public string Status { get; set; } = AppointmentStatus.Scheduled;
    public string Type { get; set; } = AppointmentType.General;
    public string? Reason { get; set; }
    public string? Notes { get; set; }
    public string? CancelledReason { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }

    public Patient Patient { get; set; } = null!;
    public User DoctorUser { get; set; } = null!;
    public AppointmentVitals? PreConsultVitals { get; set; }

    public DateTime EndsAtUtc => ScheduledAtUtc.AddMinutes(DurationMinutes);
}

public static class AppointmentTimes
{
    /// <summary>
    /// How far before a moment an appointment can start and still be running then. Staff can book at most
    /// 480 minutes; a day also covers longer ones from before that rule.
    /// </summary>
    public const int LookBackMinutes = 24 * 60;
}

public static class AppointmentStatus
{
    public const string Scheduled = "Scheduled";
    public const string Confirmed = "Confirmed";
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
    public const string NoShow = "NoShow";

    public static readonly string[] All = [Scheduled, Confirmed, InProgress, Completed, Cancelled, NoShow];

    /// <summary>The visit is still ahead, so its time may change.</summary>
    public static bool IsUpcoming(string status) => status is Scheduled or Confirmed;

    /// <summary>The visit is over or will not happen, so its details are a record and stay as they are.</summary>
    public static bool IsFinal(string status) => status is Completed or Cancelled or NoShow;
}

public static class AppointmentType
{
    public const string General = "General";
    public const string FollowUp = "FollowUp";
    public const string Emergency = "Emergency";
    public const string Procedure = "Procedure";
    public const string Teleconsult = "Teleconsult";

    public static readonly string[] All = [General, FollowUp, Emergency, Procedure, Teleconsult];
}
