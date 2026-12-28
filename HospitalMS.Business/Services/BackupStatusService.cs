using System.Text.Json;
using System.Text.RegularExpressions;
using HospitalMS.Business.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HospitalMS.Business.Services;

public interface IBackupStatusService
{
    Task<BackupStatusResponse> GetAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Reads the status files that deploy/backup/backup.sh leaves on the server. The application can only read them:
/// it cannot start a backup, open one, or reach Docker. Whatever is in the files is checked, not trusted.
/// </summary>
public sealed partial class BackupStatusService(
    IConfiguration configuration, ILogger<BackupStatusService> logger, TimeProvider? time = null) : IBackupStatusService
{
    public const string PathSetting = "Backup:StatusPath";
    private const int MaxFileBytes = 64 * 1024;
    private static readonly TimeSpan LongestRun = TimeSpan.FromHours(6);
    private static readonly TimeSpan RecoveryCheckInterval = TimeSpan.FromDays(90);

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public async Task<BackupStatusResponse> GetAsync(CancellationToken cancellationToken = default)
    {
        var problems = new List<string>();
        var notes = new List<string>();
        var attempt = await ReadAsync<AttemptFile>("last-attempt", problems, cancellationToken);
        var success = await ReadAsync<SuccessFile>("last-success", problems, cancellationToken);
        if (attempt is null && success is null && problems.Count == 0)
            return new(false, [], ["Scheduled backups are not set up on this server. See BACKUP_AND_RECOVERY.md."]);

        var check = await ReadAsync<AttemptFile>("last-recovery-check", problems, cancellationToken);
        var remote = await ReadAsync<RemoteFile>("remote", problems, cancellationToken);
        var settings = await ReadAsync<SettingsFile>("settings", problems, cancellationToken);
        var now = _time.GetUtcNow().UtcDateTime;
        var maxAge = settings?.MaxAgeHours is > 0 and <= 24 * 366 and var hours ? hours : BackupStatusResponse.DefaultMaxAgeHours;

        var set = success?.FinishedAtUtc is { } finished && SetName().IsMatch(success.Set ?? "")
            ? new BackupSet(success.Set!, finished.UtcDateTime, Math.Max(0, success.SizeBytes), Math.Max(0, success.FileCount), Version(success.SchemaVersion), Version(success.ApplicationVersion))
            : null;
        var age = set is null ? (double?)null : Math.Max(0, (now - set.FinishedAtUtc).TotalHours);
        if (set is null) problems.Add("There has been no complete backup yet.");
        else if (age > maxAge) problems.Add($"The last complete backup is {Age(age.Value)} old. It should be at most {Age(maxAge)}.");

        var last = Attempt(attempt);
        if (last is { Outcome: BackupOutcome.Failed }) problems.Add($"The last backup failed: {last.Failure}.");
        else if (last is { Outcome: BackupOutcome.Running } && now - last.StartedAtUtc > LongestRun)
            problems.Add("The last backup started, but never finished.");

        var recovery = Attempt(check);
        if (recovery is { Outcome: BackupOutcome.Failed }) problems.Add($"The last recovery test failed: {recovery.Failure}.");
        else if (recovery is null) notes.Add("It has never been tested here whether a backup can be restored.");
        else if (now - recovery.StartedAtUtc > RecoveryCheckInterval) notes.Add("The last recovery test was more than 90 days ago.");

        var copy = remote is null ? null : new RemoteBackup(remote.Configured, Outcome(remote.Outcome), remote.AttemptedAtUtc?.UtcDateTime, remote.LastSuccess?.FinishedAtUtc?.UtcDateTime);
        if (copy is { IsConfigured: true, Outcome: BackupOutcome.Failed }) problems.Add("The last backup could not be copied off the server.");
        else if (copy is not { IsConfigured: true }) notes.Add("Backups are only on this server. If it is lost, they are lost too.");

        var storage = settings?.Storage is { TotalBytes: > 0, FreeBytes: >= 0, CheckedAtUtc: { } at } disk
            ? new BackupStorage(disk.FreeBytes, disk.TotalBytes, at.UtcDateTime) : null;
        if (storage is not null && storage.FreeBytes < storage.TotalBytes / 10) problems.Add("Less than a tenth of the backup disk is free.");

        return new(true, problems, notes, set, age, maxAge, last, recovery, copy, storage, settings?.Sets);
    }

    private static BackupAttempt? Attempt(AttemptFile? file) =>
        file is { StartedAtUtc: { } started } && Outcome(file.Outcome) is { } outcome
            ? new(outcome, started.UtcDateTime, file.FinishedAtUtc?.UtcDateTime,
                outcome == BackupOutcome.Failed ? Reason(file.Failure) : null, SetName().IsMatch(file.Set ?? "") ? file.Set : null)
            : null;

    private static string? Outcome(string? value) =>
        value is BackupOutcome.Running or BackupOutcome.Succeeded or BackupOutcome.Failed ? value : null;

    /// <summary>The words of deploy/backup/lib.sh. Anything else in the file is not repeated.</summary>
    private static string Reason(string? code) => code switch
    {
        "configuration" => "the settings are not right, or a program it needs is missing",
        "disk-space" => "there is not enough free space",
        "database" => "the database could not be read",
        "files" => "the uploaded files could not be read",
        "encryption" => "it could not be encrypted or written",
        "integrity" => "the new backup was damaged",
        "interrupted" => "it was interrupted",
        "damaged-set" => "the backup is damaged",
        "restore" => "it could not be restored",
        "contents" => "the restored records or files are not complete",
        "schema" => "the restored database has another version",
        "application" => "the application cannot use the restored database",
        _ => "see the system journal of the server"
    };

    private static string Age(double hours) => hours < 48 ? $"{hours:0} hours" : $"{hours / 24:0} days";

    private static string Version(string? value) => value is not null && VersionText().IsMatch(value) ? value : "unknown";

    private async Task<T?> ReadAsync<T>(string name, List<string> problems, CancellationToken cancellationToken) where T : class
    {
        if (configuration[PathSetting] is not { Length: > 0 } directory) return null;
        var path = Path.Combine(directory, $"{name}.json");
        try
        {
            if (!File.Exists(path)) return null;
            if (new FileInfo(path).Length > MaxFileBytes) throw new JsonException("The file is too large.");
            await using var file = File.OpenRead(path);
            return await JsonSerializer.DeserializeAsync<T>(file, JsonSerializerOptions.Web, cancellationToken);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("The backup status {Name} could not be read: {Error}.", name, ex.GetType().Name);
            problems.Add("Part of the backup status could not be read.");
            return null;
        }
    }

    [GeneratedRegex(@"\A[0-9]{8}T[0-9]{6}Z\z")] private static partial Regex SetName();
    [GeneratedRegex(@"\A[A-Za-z0-9._-]{1,150}\z")] private static partial Regex VersionText();

    private sealed record AttemptFile(string? Outcome, string? Failure, DateTimeOffset? StartedAtUtc, DateTimeOffset? FinishedAtUtc, string? Set);
    private sealed record SuccessFile(string? Set, DateTimeOffset? FinishedAtUtc, long SizeBytes, int FileCount, string? SchemaVersion, string? ApplicationVersion);
    private sealed record RemoteFile(bool Configured, string? Outcome, DateTimeOffset? AttemptedAtUtc, RemoteSuccess? LastSuccess);
    private sealed record RemoteSuccess(DateTimeOffset? FinishedAtUtc);
    private sealed record SettingsFile(int MaxAgeHours, int? Sets, StorageFile? Storage);
    private sealed record StorageFile(long FreeBytes, long TotalBytes, DateTimeOffset? CheckedAtUtc);
}
