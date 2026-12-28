using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Tests.UnitTests;

public sealed class PatientLinkServiceTests : IntegrationTestBase
{
    private static readonly SubmitPatientLinkRequest Jane = new("Jane", "Doe", new DateTime(1990, 1, 1), "0771234567");

    private readonly User _account = TestFixtures.CreateUser(role: UserRoles.Patient);
    private readonly User _clerk = TestFixtures.CreateUser(role: UserRoles.Receptionist);
    private readonly Patient _record = TestFixtures.CreatePatient(medicalRecordNumber: "MRN-1");
    private PatientLinkService _service = null!;

    protected override async Task SeedAsync(HospitalDbContext context)
    {
        context.AddRange(_account, _clerk, _record);
        await context.SaveChangesAsync();
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _service = new PatientLinkService(Context);
    }

    private async Task<PatientLinkReviewResponse> SubmitAsync(SubmitPatientLinkRequest? request = null)
    {
        await _service.SubmitAsync(_account.Id, request ?? Jane);
        return Assert.Single(await _service.GetPendingAsync());
    }

    private async Task<Guid?> LinkedRecordAsync() =>
        (await CreateContext().Users.SingleAsync(u => u.Id == _account.Id)).LinkedPatientId;

    [Fact]
    public async Task Submit_NeverLinksByItself_EvenWhenEverythingMatches()
    {
        var request = await SubmitAsync(Jane with { MedicalRecordNumber = "mrn-1" });

        Assert.Null(await LinkedRecordAsync());
        var match = Assert.Single(request.Matches);
        Assert.Equal(_record.Id, match.PatientId);
        Assert.True(match is { SameMedicalRecordNumber: true, SameName: true, SameDateOfBirth: true, HasAccount: false });
    }

    [Fact]
    public async Task Pending_SuggestsNothing_WhenNothingFits()
    {
        var request = await SubmitAsync(Jane with { LastName = "Moyo" });
        Assert.Empty(request.Matches);
    }

    [Fact]
    public async Task Submit_RefusesASecondWaitingRequest_AndAllowsOneAfterWithdrawing()
    {
        await SubmitAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.SubmitAsync(_account.Id, Jane));

        Assert.True(await _service.WithdrawAsync(_account.Id));
        Assert.False(await _service.WithdrawAsync(_account.Id));
        await SubmitAsync();
    }

    [Fact]
    public async Task Submit_IsOnlyForPatientAccounts() =>
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.SubmitAsync(_clerk.Id, Jane));

    [Fact]
    public async Task Submit_RefusesBadDetails()
    {
        foreach (var bad in new[]
                 {
                     Jane with { FirstName = " " },
                     Jane with { LastName = new string('x', 101) },
                     Jane with { PhoneNumber = "" },
                     Jane with { DateOfBirth = default },
                     Jane with { DateOfBirth = DateTime.UtcNow.AddDays(2) },
                     Jane with { MedicalRecordNumber = new string('1', 33) }
                 })
            await Assert.ThrowsAsync<ArgumentException>(() => _service.SubmitAsync(_account.Id, bad));

        Assert.Empty(await _service.GetPendingAsync());
    }

    [Fact]
    public async Task Approve_LinksTheChosenRecord_AndRemembersWhoDecided()
    {
        var request = await SubmitAsync();
        await _service.ApproveAsync(request.Id, _clerk.Id, new(_record.Id, null, IdentityChecked: true));

        Assert.Equal(_record.Id, await LinkedRecordAsync());
        var decided = Assert.Single(await _service.GetRecentlyReviewedAsync());
        Assert.Equal((PatientLinkStatus.Approved, _clerk.Username, "MRN-1"), (decided.Status, decided.ReviewedBy, decided.PatientMrn));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.SubmitAsync(_account.Id, Jane));
    }

    [Fact]
    public async Task Approve_CanCreateTheRecordOfANewPatient()
    {
        var request = await SubmitAsync(Jane with { FirstName = "Rudo", LastName = "Moyo" });
        await _service.ApproveAsync(request.Id, _clerk.Id, new(null, " MRN-2 ", IdentityChecked: true));

        var created = await CreateContext().Patients.SingleAsync(p => p.MedicalRecordNumber == "MRN-2");
        Assert.Equal(("Rudo", "Moyo", Jane.PhoneNumber, _account.Email),
            (created.FirstName, created.LastName, created.PhoneNumber, created.Email));
        Assert.Equal(created.Id, await LinkedRecordAsync());
    }

    [Fact]
    public async Task Approve_RefusesWithoutIdentityCheckOrAClearChoice()
    {
        var request = await SubmitAsync();
        foreach (var bad in new ApprovePatientLinkRequest[]
                 {
                     new(_record.Id, null, IdentityChecked: false),
                     new(null, null, true),
                     new(_record.Id, "MRN-2", true),
                     new(Guid.NewGuid(), null, true)
                 })
            await Assert.ThrowsAsync<ArgumentException>(() => _service.ApproveAsync(request.Id, _clerk.Id, bad));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ApproveAsync(request.Id, _clerk.Id, new(null, "MRN-1", true)));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.ApproveAsync(Guid.NewGuid(), _clerk.Id, new(_record.Id, null, true)));
        Assert.Null(await LinkedRecordAsync());
    }

    [Fact]
    public async Task Approve_RefusesARecordThatAlreadyHasAnAccount()
    {
        var other = TestFixtures.CreateUser(role: UserRoles.Patient);
        other.LinkedPatientId = _record.Id;
        Context.Users.Add(other);
        await Context.SaveChangesAsync();

        var request = await SubmitAsync();
        Assert.True(Assert.Single(request.Matches).HasAccount);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.ApproveAsync(request.Id, _clerk.Id, new(_record.Id, null, true)));
    }

    [Fact]
    public async Task Reject_TellsThePatientWhy_AndLetsThemTryAgain()
    {
        var request = await SubmitAsync();
        await Assert.ThrowsAsync<ArgumentException>(() => _service.RejectAsync(request.Id, _clerk.Id, " "));
        await _service.RejectAsync(request.Id, _clerk.Id, "Please bring your passport.");

        var mine = await _service.GetMineAsync(_account.Id);
        Assert.Equal((PatientLinkStatus.Rejected, "Please bring your passport."), (mine!.Status, mine.ReviewNotes));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.ApproveAsync(request.Id, _clerk.Id, new(_record.Id, null, true)));
        await SubmitAsync();
    }

    [Fact]
    public async Task Revoke_TakesAccessAway()
    {
        var request = await SubmitAsync();
        await _service.ApproveAsync(request.Id, _clerk.Id, new(_record.Id, null, true));
        await _service.RevokeAsync(request.Id, _clerk.Id, "Wrong record.");

        Assert.Null(await LinkedRecordAsync());
        Assert.Null(await TestFixtures.PortalService(CreateContext()).GetProfileAsync(_account.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.RevokeAsync(request.Id, _clerk.Id, "Again."));
    }
}
