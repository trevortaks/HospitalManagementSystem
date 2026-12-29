using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Tests.UnitTests;

public sealed class VisitQueueTests : IntegrationTestBase
{
    private readonly VisitSample _sample = new();
    private readonly HospitalClock _clock = new(TimeZoneInfo.Utc, new FixedTime(VisitSample.Now.AddHours(1)));

    protected override Task SeedAsync(HospitalDbContext context) => _sample.SaveAsync(context);

    private TestUser DoctorUser => new(_sample.Doctor.Id, UserRoles.Doctor);
    private static TestUser Someone(string role) => new(Guid.NewGuid(), role);
    private ResultReviewService Results(TestUser user) => new(CreateContext(), _clock, user);
    private PatientTimelineService Timeline(TestUser user) => new(CreateContext(), user, HospitalMS.Business.Models.HospitalIdentity.Default);

    // ── Boards ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task Board_ShowsTheDay_WithEverythingForTheQueue()
    {
        var board = await new VisitQueueService(CreateContext(), _clock).GetBoardAsync(null, _sample.Doctor.Id, [AppointmentStatus.InProgress], null);
        var visit = Assert.Single(board.Visits);
        Assert.Equal((_sample.Visit.Id, 1, _sample.Encounter.Id, 1, 2, 72),
            (visit.Id, visit.QueueNumber, visit.OpenEncounterId, visit.PendingResults, visit.ResultsToReview, visit.Vitals!.HeartRateBpm));
        Assert.Equal(VisitSample.Now.AddMinutes(5), visit.StatusSinceUtc);
        // The counts are for the whole day, not only for what the filter shows.
        Assert.Equal((1, 1), (board.Counts[AppointmentStatus.InProgress], board.Counts[AppointmentStatus.Scheduled]));
    }

    [Fact]
    public async Task Board_GoesByTheDayInTheHospital_AndFindsByWords()
    {
        var service = new VisitQueueService(CreateContext(), _clock);
        Assert.Empty((await service.GetBoardAsync(new(2027, 1, 5), null, [], null)).Visits);
        Assert.Equal(_sample.OtherVisit.Id, Assert.Single((await service.GetBoardAsync(null, null, [], "other")).Visits).Id);

        // At 12:00 UTC on Monday it is already Tuesday in Auckland; both visits were on its Monday.
        var auckland = new HospitalClock(TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland"), new FixedTime(VisitSample.Now.AddHours(3)));
        Assert.Empty((await new VisitQueueService(CreateContext(), auckland).GetBoardAsync(null, null, [], null)).Visits);
        Assert.Equal(2, (await new VisitQueueService(CreateContext(), auckland).GetBoardAsync(new(2027, 1, 4), null, [], null)).Visits.Count);
    }

    [Fact]
    public async Task Unbilled_ListsClosedEncounters_WithoutAnInvoice()
    {
        var service = new VisitQueueService(CreateContext(), _clock);
        Assert.Empty(await service.GetUnbilledAsync(30));
        await TestServices.Encounters(CreateContext(), _clock).CloseAsync(_sample.Encounter.Id);
        Assert.Equal(_sample.Encounter.Id, Assert.Single(await service.GetUnbilledAsync(30)).EncounterId);

        var invoice = TestFixtures.CreateInvoice(patientId: _sample.Patient.Id, createdByUserId: _sample.Doctor.Id);
        invoice.EncounterId = _sample.Encounter.Id;
        Context.Add(invoice);
        await Context.SaveChangesAsync();
        Assert.Empty(await service.GetUnbilledAsync(30));
    }

    // ── Results ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task Results_GoFromOrderToReview_ByTheSignedInDoctor()
    {
        var before = await Results(DoctorUser).GetWorklistAsync(new(State: ResultState.AwaitingReview));
        Assert.Equal([ResultKind.Lab, ResultKind.Imaging], before.Page.Items.Select(i => i.Kind));
        Assert.True(before.Page.Items[0].HasAbnormal);
        Assert.Equal((1, 0, 2, 0), (before.Counts[ResultState.AwaitingProcessing], before.Counts[ResultState.InProgress],
            before.Counts[ResultState.AwaitingReview], before.Counts[ResultState.Reviewed]));

        await Results(DoctorUser).ReviewAsync(ResultKind.Lab, _sample.Resulted.Id);
        await Results(DoctorUser).ReviewAsync(ResultKind.Imaging, _sample.Reported.Id);
        var reviewed = await Results(DoctorUser).GetWorklistAsync(new(State: ResultState.Reviewed));
        Assert.Equal(2, reviewed.Page.Total);
        Assert.All(reviewed.Page.Items, i => Assert.Equal((_clock.UtcNow, _sample.Doctor.Username), (i.ReviewedAtUtc, i.ReviewedByName)));

        // Whoever reviewed first stays on record.
        await Assert.ThrowsAsync<InvalidOperationException>(() => Results(DoctorUser).ReviewAsync(ResultKind.Lab, _sample.Resulted.Id));
    }

    [Fact]
    public async Task ANewResult_NeedsReviewAgain()
    {
        await Results(DoctorUser).ReviewAsync(ResultKind.Lab, _sample.Resulted.Id);
        var order = (await Context.LabOrders.FindAsync(_sample.Resulted.Id))!;
        order.ResultedAtUtc = _clock.UtcNow.AddMinutes(1);
        await Context.SaveChangesAsync();
        Assert.Contains((await Results(DoctorUser).GetWorklistAsync(new(State: ResultState.AwaitingReview))).Page.Items, i => i.Id == order.Id);
    }

    [Fact]
    public async Task Review_NeedsAResult_AndADoctor()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Results(DoctorUser).ReviewAsync(ResultKind.Lab, _sample.Ordered.Id));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Results(Someone(UserRoles.Nurse)).ReviewAsync(ResultKind.Lab, _sample.Resulted.Id));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Results(DoctorUser).ReviewAsync(ResultKind.Lab, Guid.NewGuid()));
    }

    [Theory]
    [InlineData(UserRoles.LabTechnician, ResultKind.Lab, 2)]
    [InlineData(UserRoles.Radiologist, ResultKind.Imaging, 1)]
    public async Task Departments_SeeOnlyTheirOwnOrders(string role, string kind, int count)
    {
        var list = await Results(Someone(role)).GetWorklistAsync(new());
        Assert.Equal(count, list.Page.Total);
        Assert.All(list.Page.Items, i => Assert.Equal(kind, i.Kind));
        var other = kind == ResultKind.Lab ? ResultKind.Imaging : ResultKind.Lab;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Results(Someone(role)).GetWorklistAsync(new(other)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Results(Someone(UserRoles.Receptionist)).GetWorklistAsync(new()));
    }

    // ── Timeline ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Timeline_HasTheWholeVisit_ForADoctor()
    {
        var timeline = (await Timeline(DoctorUser).GetAsync(_sample.Patient.Id, new()))!;
        Assert.Null(timeline.NextBeforeUtc);
        Assert.Equal(timeline.Events.OrderByDescending(e => e.AtUtc).Select(e => e.AtUtc), timeline.Events.Select(e => e.AtUtc));
        Assert.Equal(TimelineEventType.All.Order(), timeline.Events.Select(e => e.Type).Distinct().Order());
        Assert.Contains(timeline.Events, e => e.Detail == "Haemoglobin 13.5 g/dL (L)" && e.Status == "Awaiting review");
        Assert.Equal(2, timeline.Events.Count(e => e.Type == TimelineEventType.Billing)); // not the draft
    }

    [Fact]
    public async Task Timeline_InPages_SkipsAndRepeatsNothing()
    {
        var all = (await Timeline(DoctorUser).GetAsync(_sample.Patient.Id, new()))!.Events;
        var read = new List<TimelineEvent>();
        DateTime? before = null;
        do
        {
            var page = (await Timeline(DoctorUser).GetAsync(_sample.Patient.Id, new(BeforeUtc: before, Take: 3)))!;
            read.AddRange(page.Events);
            before = page.NextBeforeUtc;
        } while (before is not null);
        Assert.Equal(all, read);
    }

    [Fact]
    public async Task Timeline_FiltersByTypeAndDate()
    {
        Assert.Equal(3, (await Timeline(DoctorUser).GetAsync(_sample.Patient.Id, new(TimelineEventType.Lab)))!.Events.Count);
        Assert.Equal(2, (await Timeline(DoctorUser).GetAsync(_sample.Patient.Id, new(TimelineEventType.Lab, BeforeUtc: VisitSample.Now.AddMinutes(20))))!.Events.Count);
        Assert.Single((await Timeline(DoctorUser).GetAsync(_sample.Patient.Id, new(TimelineEventType.Lab, FromUtc: VisitSample.Now.AddMinutes(20))))!.Events);
    }

    [Fact]
    public async Task Timeline_ShowsEachRoleOnlyWhatItMaySee()
    {
        var reception = (await Timeline(Someone(UserRoles.Receptionist)).GetAsync(_sample.Patient.Id, new()))!;
        Assert.Equal(["Appointment", "Arrival", "Billing"], reception.Events.Select(e => e.Type).Distinct().Order());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            Timeline(Someone(UserRoles.Receptionist)).GetAsync(_sample.Patient.Id, new(TimelineEventType.Diagnosis)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Timeline(Someone(UserRoles.Pharmacist)).GetAsync(_sample.Patient.Id, new()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            Timeline(new(_sample.Account.Id, UserRoles.Patient)).GetAsync(_sample.Patient.Id, new()));
        Assert.Null(await Timeline(DoctorUser).GetAsync(Guid.NewGuid(), new()));
    }

    [Fact]
    public async Task Patients_SeeTheirOwnTimeline_AndNothingInternal()
    {
        var own = (await Timeline(new(_sample.Account.Id, UserRoles.Patient)).GetOwnAsync(new()))!;
        Assert.Equal(["Appointment", "Encounter", "Prescription"], own.Events.Select(e => e.Type).Distinct().Order());
        Assert.DoesNotContain(own.Events, e => e.Detail?.Contains("Private") == true);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            Timeline(new(_sample.Account.Id, UserRoles.Patient)).GetOwnAsync(new(TimelineEventType.Lab)));

        var other = (await Timeline(new(_sample.OtherAccount.Id, UserRoles.Patient)).GetOwnAsync(new()))!;
        Assert.Equal(_sample.OtherVisit.Id, Assert.Single(other.Events).LinkId);
        Assert.Null(await Timeline(Someone(UserRoles.Patient)).GetOwnAsync(new()));
    }
}
