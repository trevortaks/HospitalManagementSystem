using HospitalMS.Business.Services;
using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace HospitalMS.Tests.UnitTests;

public sealed class AttentionTests : IntegrationTestBase
{
    private readonly VisitSample _sample = new();
    private readonly HospitalClock _clock = new(TimeZoneInfo.Utc, new FixedTime(VisitSample.Now.AddHours(1)));

    protected override async Task SeedAsync(HospitalDbContext context)
    {
        await _sample.SaveAsync(context);
        context.Add(new PatientLinkRequest { UserId = _sample.Account.Id, FirstName = "Jane", LastName = "Doe", PhoneNumber = "1" });
        context.Add(new PatientLinkRequest { UserId = _sample.OtherAccount.Id, FirstName = "Old", LastName = "Doe", PhoneNumber = "1", Status = PatientLinkStatus.Approved });
        _sample.OtherVisit.Status = AppointmentStatus.CheckedIn;
        await context.SaveChangesAsync();
    }

    private async Task<string> ForAsync(string role, Guid? id = null)
    {
        var user = new TestUser(id ?? Guid.NewGuid(), role);
        var context = CreateContext();
        var items = await new AttentionService(context, new ResultReviewService(context, _clock, user), new VisitQueueService(context, _clock), new BackupStatusService(new ConfigurationBuilder().Build(), NullLogger<BackupStatusService>.Instance), user).GetAsync();
        return string.Join(", ", items.Select(i => $"{i.Kind} {i.Count}"));
    }

    [Fact]
    public async Task EachRole_SeesItsOwnWork()
    {
        Assert.Equal("PatientsToTriage 1", await ForAsync(UserRoles.Nurse));
        Assert.Equal("PatientLinks 1", await ForAsync(UserRoles.Receptionist));
        Assert.Equal("PatientLinks 1", await ForAsync(UserRoles.Admin));
        Assert.Equal("TestsToProcess 1", await ForAsync(UserRoles.LabTechnician));
        Assert.Equal("", await ForAsync(UserRoles.Radiologist));
        Assert.Equal("PrescriptionsToDispense 1", await ForAsync(UserRoles.Pharmacist));
        Assert.Equal("DraftInvoices 1", await ForAsync(UserRoles.AccountsManager));
        Assert.Equal("", await ForAsync(UserRoles.Patient));
    }

    [Fact]
    public async Task ADoctor_SeesOnlyTheirOwnPatientsAndResults()
    {
        Assert.Equal("ResultsToReview 2", await ForAsync(UserRoles.Doctor, _sample.Doctor.Id));
        Assert.Equal("", await ForAsync(UserRoles.Doctor));

        await using (var context = CreateContext())
        {
            context.Appointments.Single(a => a.Id == _sample.Visit.Id).Status = AppointmentStatus.WaitingForDoctor;
            await context.SaveChangesAsync();
        }
        Assert.Equal("PatientsWaiting 1, ResultsToReview 2", await ForAsync(UserRoles.Doctor, _sample.Doctor.Id));
    }
}
