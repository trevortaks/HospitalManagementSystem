using System.Net;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using Microsoft.AspNetCore.Hosting;

namespace HospitalMS.Tests.IntegrationTests;

public sealed class SystemStatusPageTests : WebWorkflow
{
    private readonly DirectoryInfo _status = Directory.CreateTempSubdirectory("hms-backup-status-");

    protected override void ConfigureApi(IWebHostBuilder host) => host.UseSetting(BackupStatusService.PathSetting, _status.FullName);

    public override async Task DisposeAsync()
    {
        await base.DisposeAsync();
        _status.Delete(recursive: true);
    }

    [PostgresFact]
    public async Task Admins_SeeWhatIsWrong_OnThePageAndTheBell()
    {
        await AddStaffAsync("boss", UserRoles.Admin);
        await AddStaffAsync("dr.banda", UserRoles.Doctor);
        var boss = await SignInAsync("boss");
        Assert.Contains("Scheduled backups are not set up", await boss.OpenAsync("/system-status"));
        Assert.DoesNotContain("Problems with backups", await boss.OpenAsync("/attention"));

        await File.WriteAllTextAsync(Path.Combine(_status.FullName, "last-attempt.json"),
            """{"outcome":"failed","failure":"disk-space","startedAtUtc":"2026-12-28T01:30:00Z"}""");
        var page = await boss.OpenAsync("/system-status");
        Assert.Contains("There has been no complete backup yet.", page);
        Assert.Contains("The last backup failed: there is not enough free space.", page);
        Assert.Contains("Problems with backups", await boss.OpenAsync("/attention"));

        Assert.Equal(HttpStatusCode.Forbidden, await (await SignInAsync("dr.banda")).StatusAsync("/system-status"));
    }
}
