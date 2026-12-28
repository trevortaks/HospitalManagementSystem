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

    /// <summary>When reception checked the patient in.</summary>
    public DateTime? ArrivedAtUtc { get; set; }

    /// <summary>The patient's number in the waiting room; it starts at 1 every day.</summary>
    public int? QueueNumber { get; set; }

    /// <summary>The patient came without an appointment.</summary>
    public bool IsWalkIn { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }

    public Patient Patient { get; set; } = null!;
    public User DoctorUser { get; set; } = null!;
    public AppointmentVitals? PreConsultVitals { get; set; }
    public ICollection<AppointmentStatusChange> StatusChanges { get; set; } = [];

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
    public const string CheckedIn = "CheckedIn";
    public const string InTriage = "InTriage";
    public const string WaitingForDoctor = "WaitingForDoctor";
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
    public const string NoShow = "NoShow";

    public static readonly string[] All =
        [Scheduled, Confirmed, CheckedIn, InTriage, WaitingForDoctor, InProgress, Completed, Cancelled, NoShow];

    /// <summary>The visit is still ahead, so its time may change.</summary>
    public static bool IsUpcoming(string status) => status is Scheduled or Confirmed;

    /// <summary>The visit is over or will not happen, so its details are a record and stay as they are.</summary>
    public static bool IsFinal(string status) => status is Completed or Cancelled or NoShow;
}

/// <summary>One step in an appointment's life. Rows are only ever added.</summary>
public sealed class AppointmentStatusChange
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AppointmentId { get; set; }

    /// <summary>Null when the appointment was made. The same as the new one when only the time changed.</summary>
    public string? FromStatus { get; set; }
    public string ToStatus { get; set; } = string.Empty;
    public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;
    public Guid ChangedByUserId { get; set; }
    public string? Reason { get; set; }

    public Appointment Appointment { get; set; } = null!;
    public User ChangedByUser { get; set; } = null!;
}

public static class AppointmentType
{
    public const string General = "General";
    public const string FollowUp = "FollowUp";
    public const string Emergency = "Emergency";
    public const string Procedure = "Procedure";
    public const string Teleconsult = "Teleconsult";

    public static readonly string[] All = [General, FollowUp, Emergency, Procedure, Teleconsult];

    /// <summary>What a type is called on a page.</summary>
    public static string Label(string type) => type == FollowUp ? "Follow-up" : type;
}
