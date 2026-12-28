using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace HospitalMS.Tests.UnitTests;

public sealed class BackupStatusServiceTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 28, 8, 0, 0, DateTimeKind.Utc);
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("hms-backup-status-");

    public void Dispose() => _directory.Delete(recursive: true);

    private void Write(string name, string json) => File.WriteAllText(Path.Combine(_directory.FullName, $"{name}.json"), json);

    private Task<BackupStatusResponse> GetAsync(string? path = null) => new BackupStatusService(
        new ConfigurationBuilder().AddInMemoryCollection([new(BackupStatusService.PathSetting, path ?? _directory.FullName)]).Build(),
        NullLogger<BackupStatusService>.Instance, new FixedTime(Now)).GetAsync();

    /// <summary>The files as backup.sh and restore.sh write them after a good night.</summary>
    private void WriteHealthy()
    {
        Write("last-attempt", """{"outcome":"succeeded","startedAtUtc":"2026-12-28T01:30:00Z","finishedAtUtc":"2026-12-28T01:31:00Z"}""");
        Write("last-success", """{"set":"20261228T013000Z","startedAtUtc":"2026-12-28T01:30:00Z","finishedAtUtc":"2026-12-28T01:31:00Z","applicationVersion":"c93b350","schemaVersion":"20261228145410_AddForeignKeyIndexes","fileCount":7,"sizeBytes":1048576}""");
        Write("last-recovery-check", """{"set":"20261227T013000Z","outcome":"succeeded","failure":null,"startedAtUtc":"2026-12-27T09:00:00Z","finishedAtUtc":"2026-12-27T09:01:00Z","durationSeconds":60}""");
        Write("remote", """{"configured":true,"outcome":"succeeded","failure":null,"attemptedAtUtc":"2026-12-28T01:32:00Z","lastSuccess":{"set":"20261228T013000Z","finishedAtUtc":"2026-12-28T01:32:00Z"}}""");
        Write("settings", """{"maxAgeHours":26,"remoteConfigured":true,"sets":9,"storage":{"freeBytes":600,"totalBytes":1000,"checkedAtUtc":"2026-12-28T01:31:00Z"}}""");
    }

    [Fact]
    public async Task WithoutScheduledBackups_ItSaysSo_AndReportsNoProblem()
    {
        foreach (var path in new[] { _directory.FullName, Path.Combine(_directory.FullName, "missing"), "" })
        {
            var status = await GetAsync(path);
            Assert.False(status.IsConfigured);
            Assert.Empty(status.Problems);
        }
    }

    [Fact]
    public async Task AGoodNight_HasNoProblems()
    {
        WriteHealthy();
        var status = await GetAsync();

        Assert.True(status.IsConfigured);
        Assert.Empty(status.Problems);
        Assert.Empty(status.Notes);
        Assert.Equal(new BackupSet("20261228T013000Z", Now.Date.AddMinutes(91), 1048576, 7, "20261228145410_AddForeignKeyIndexes", "c93b350"), status.LastSuccess);
        Assert.Equal(6.48, status.AgeHours!.Value, 2);
        Assert.Equal(BackupOutcome.Succeeded, status.LastRecoveryCheck!.Outcome);
        Assert.Equal(Now.Date.AddMinutes(92), status.Remote!.LastSuccessUtc);
        Assert.Equal(9, status.Sets);
    }

    [Fact]
    public async Task AFailedBackup_IsToldInWords_BesideTheLastGoodOne()
    {
        WriteHealthy();
        Write("last-attempt", """{"outcome":"failed","failure":"disk-space","startedAtUtc":"2026-12-28T07:00:00Z","finishedAtUtc":"2026-12-28T07:00:01Z"}""");
        var status = await GetAsync();
        Assert.Equal(["The last backup failed: there is not enough free space."], status.Problems);
        Assert.Equal("20261228T013000Z", status.LastSuccess!.Set);
    }

    [Theory]
    [InlineData("last-success", """{"set":"20261226T013000Z","finishedAtUtc":"2026-12-26T01:31:00Z"}""", "The last complete backup is 2 days old. It should be at most 26 hours.")]
    [InlineData("last-attempt", """{"outcome":"running","startedAtUtc":"2026-12-28T01:30:00Z"}""", "The last backup started, but never finished.")]
    [InlineData("last-recovery-check", """{"outcome":"failed","failure":"contents","startedAtUtc":"2026-12-28T07:00:00Z"}""", "The last recovery test failed: the restored records or files are not complete.")]
    [InlineData("remote", """{"configured":true,"outcome":"failed","failure":"remote"}""", "The last backup could not be copied off the server.")]
    [InlineData("settings", """{"storage":{"freeBytes":99,"totalBytes":1000,"checkedAtUtc":"2026-12-28T01:31:00Z"}}""", "Less than a tenth of the backup disk is free.")]
    [InlineData("settings", "{ half a fi", "Part of the backup status could not be read.")]
    public async Task EachProblem_IsReported(string file, string content, string problem)
    {
        WriteHealthy();
        Write(file, content);
        Assert.Equal([problem], (await GetAsync()).Problems);
    }

    [Fact]
    public async Task ABackupThatRunsNow_IsNoProblem()
    {
        WriteHealthy();
        Write("last-attempt", """{"outcome":"running","startedAtUtc":"2026-12-28T07:58:00Z"}""");
        Assert.Empty((await GetAsync()).Problems);
    }

    [Fact]
    public async Task TextFromTheFiles_IsNotRepeated()
    {
        WriteHealthy();
        Write("last-attempt", """{"outcome":"failed","failure":"password=secret","startedAtUtc":"2026-12-28T07:00:00Z"}""");
        Write("last-success", """{"set":"../../etc/passwd","finishedAtUtc":"2026-12-28T01:31:00Z","applicationVersion":"<b>x</b>"}""");
        var status = await GetAsync();
        Assert.Null(status.LastSuccess);
        Assert.Equal(["There has been no complete backup yet.", "The last backup failed: see the system journal of the server."], status.Problems);
    }
}
