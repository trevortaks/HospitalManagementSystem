namespace HospitalMS.Business.Models;

public sealed record CreateAppointmentRequest(
    Guid PatientId,
    Guid DoctorUserId,
    DateTime ScheduledAtUtc,
    /// <summary>Null for the hospital's usual length.</summary>
    int? DurationMinutes = null,
    string Type = "General",
    string? Reason = null,
    string? Notes = null);

public sealed record UpdateAppointmentRequest(
    DateTime ScheduledAtUtc,
    int DurationMinutes,
    string Type,
    string? Reason,
    string? Notes,
    /// <summary>Another doctor to take over; null keeps the current one.</summary>
    Guid? DoctorUserId = null,
    /// <summary>The version the user was looking at. When it is no longer the latest, nothing is saved.</summary>
    uint? Version = null);

public sealed record CancelAppointmentRequest(string? Reason);

public sealed record PatchAppointmentStatusRequest(string Status, string? Reason = null);

/// <summary>A patient who came without an appointment. They are checked in at once, at the doctor's next free time.</summary>
public sealed record RegisterWalkInRequest(
    Guid PatientId, Guid DoctorUserId, int? DurationMinutes = null, string Type = "General", string? Reason = null);

/// <param name="ToUtc">Not included.</param>
/// <param name="Text">Words from the patient's name, record number or phone number.</param>
public sealed record AppointmentSearch(
    Guid? PatientId = null, Guid? DoctorUserId = null, string? Status = null,
    DateTime? FromUtc = null, DateTime? ToUtc = null, string? Text = null,
    string? Type = null, bool OldestFirst = false);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize)
{
    public int Pages => Math.Max(1, (Total + PageSize - 1) / PageSize);
}

public sealed record AppointmentStatusChangeResponse(
    string? FromStatus, string ToStatus, DateTime ChangedAtUtc, string ChangedByName, string? Reason);

public sealed record RecordAppointmentVitalsRequest(
    decimal? HeightCm = null,
    decimal? WeightKg = null,
    decimal? TemperatureCelsius = null,
    int? BloodPressureSystolic = null,
    int? BloodPressureDiastolic = null,
    int? HeartRateBpm = null,
    int? RespiratoryRate = null,
    decimal? OxygenSaturationPct = null,
    string? Notes = null);

public sealed record AppointmentVitalsResponse(
    Guid Id,
    Guid AppointmentId,
    Guid RecordedByUserId,
    string RecordedByName,
    DateTime RecordedAtUtc,
    decimal? HeightCm,
    decimal? WeightKg,
    decimal? TemperatureCelsius,
    int? BloodPressureSystolic,
    int? BloodPressureDiastolic,
    int? HeartRateBpm,
    int? RespiratoryRate,
    decimal? OxygenSaturationPct,
    string? Notes);

public sealed record AppointmentResponse(
    Guid Id,
    Guid PatientId,
    string PatientName,
    string PatientMrn,
    Guid DoctorUserId,
    string DoctorName,
    DateTime ScheduledAtUtc,
    int DurationMinutes,
    string Status,
    string Type,
    string? Reason,
    string? Notes,
    string? CancelledReason,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    AppointmentVitalsResponse? PreConsultVitals = null,
    DateTime? PatientDateOfBirth = null,
    uint Version = 0,
    DateTime? ArrivedAtUtc = null,
    int? QueueNumber = null,
    bool IsWalkIn = false)
{
    public DateTime EndsAtUtc => ScheduledAtUtc.AddMinutes(DurationMinutes);
}
