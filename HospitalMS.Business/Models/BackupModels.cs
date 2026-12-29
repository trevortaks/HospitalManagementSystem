namespace HospitalMS.Business.Models;

/// <summary>
/// What an Admin sees about the backups. It comes from the status files of deploy/backup: times, sizes and
/// versions, never anything from the database, a key, or the address of a storage.
/// </summary>
/// <param name="IsConfigured">False until the first scheduled backup has run on the server.</param>
/// <param name="Problems">What needs someone's attention, in words. Empty when all is well.</param>
/// <param name="Notes">Worth doing, but nothing is broken.</param>
public sealed record BackupStatusResponse(
    bool IsConfigured,
    IReadOnlyList<string> Problems,
    IReadOnlyList<string> Notes,
    BackupSet? LastSuccess = null,
    double? AgeHours = null,
    int MaxAgeHours = BackupStatusResponse.DefaultMaxAgeHours,
    BackupAttempt? LastAttempt = null,
    BackupAttempt? LastRecoveryCheck = null,
    RemoteBackup? Remote = null,
    BackupStorage? Storage = null,
    int? Sets = null)
{
    public const int DefaultMaxAgeHours = 26;
}

public sealed record BackupSet(
    string Set, DateTime FinishedAtUtc, long SizeBytes, int FileCount, string SchemaVersion, string ApplicationVersion);

/// <param name="Outcome">One of <see cref="BackupOutcome"/>.</param>
/// <param name="Failure">Why it failed, in words for an Admin.</param>
public sealed record BackupAttempt(string Outcome, DateTime StartedAtUtc, DateTime? FinishedAtUtc, string? Failure, string? Set = null);

public sealed record RemoteBackup(bool IsConfigured, string? Outcome, DateTime? AttemptedAtUtc, DateTime? LastSuccessUtc);

public sealed record BackupStorage(long FreeBytes, long TotalBytes, DateTime CheckedAtUtc);

public static class BackupOutcome
{
    public const string Running = "running";
    public const string Succeeded = "succeeded";
    public const string Failed = "failed";
}
