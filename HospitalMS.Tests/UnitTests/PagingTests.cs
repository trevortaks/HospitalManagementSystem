using HospitalMS.Business.Models;
using HospitalMS.Business.Repositories;
using HospitalMS.Business.Services;
using HospitalMS.Data.Persistence;

namespace HospitalMS.Tests.UnitTests;

public sealed class PagingTests : IntegrationTestBase
{
    private PatientService _patients = null!;
    private AppointmentService _appointments = null!;
    private Guid _doctorId;

    protected override async Task SeedAsync(HospitalDbContext context)
    {
        // 30 active patients named Patient01..Patient30 "Test", plus two named ones and one archived.
        // Fixed MRNs: the default ones are random hex, which can contain a search term such as "ada".
        for (var i = 1; i <= 30; i++)
            context.Patients.Add(TestFixtures.CreatePatient(firstName: $"Patient{i:00}", lastName: "Test", medicalRecordNumber: $"MRN-P{i:00}"));

        var ada = TestFixtures.CreatePatient(firstName: "Ada", lastName: "Lovelace", medicalRecordNumber: "MRN-ADA-1");
        ada.PhoneNumber = "+1-555-0100";
        context.Patients.Add(ada);
        context.Patients.Add(TestFixtures.CreatePatient(firstName: "Alan", lastName: "Turing", medicalRecordNumber: "MRN-ALAN-1"));

        var archived = TestFixtures.CreatePatient(firstName: "Ada", lastName: "Byron", medicalRecordNumber: "MRN-BYRON-1");
        archived.IsArchived = true;
        context.Patients.Add(archived);

        var doctor = TestFixtures.CreateUser(username: "drhopper", role: "Doctor");
        doctor.FirstName = "Grace";
        doctor.LastName = "Hopper";
        context.Users.Add(doctor);
        _doctorId = doctor.Id;

        context.Appointments.Add(TestFixtures.CreateAppointment(patientId: ada.Id, doctorUserId: doctor.Id));
        await context.SaveChangesAsync();
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _patients = new PatientService(new EfRepository<HospitalMS.Data.Persistence.Entities.Patient>(Context));
        _appointments = new AppointmentService(Context);
    }

    [Theory]
    [InlineData(null, null, 1, PageRequest.DefaultPageSize)]
    [InlineData(0, 0, 1, 1)]
    [InlineData(-5, 10_000, 1, PageRequest.MaxPageSize)]
    [InlineData(3, 10, 3, 10)]
    public void PageRequest_ClampsOutOfRangeValues(int? page, int? size, int expectedPage, int expectedSize)
    {
        var request = new PageRequest(page, size);
        Assert.Equal(expectedPage, request.Page);
        Assert.Equal(expectedSize, request.PageSize);
    }

    [Fact]
    public async Task GetPageAsync_ReturnsOnePageAndTheTotal()
    {
        var first = await _patients.GetPageAsync(archived: false, search: null, new PageRequest(1, 10));
        var last = await _patients.GetPageAsync(archived: false, search: null, new PageRequest(4, 10));

        Assert.Equal(32, first.TotalCount);
        Assert.Equal(4, first.TotalPages);
        Assert.Equal(10, first.Count);
        Assert.Equal((1, 10), (first.FirstItem, first.LastItem));
        Assert.False(first.HasPrevious);
        Assert.True(first.HasNext);

        Assert.Equal(2, last.Count);
        Assert.Equal((31, 32), (last.FirstItem, last.LastItem));
        Assert.False(last.HasNext);
    }

    [Fact]
    public async Task GetPageAsync_PagesDoNotOverlapAndAreSortedByName()
    {
        var all = new List<PatientResponse>();
        for (var page = 1; page <= 4; page++)
            all.AddRange(await _patients.GetPageAsync(false, null, new PageRequest(page, 10)));

        Assert.Equal(32, all.Select(p => p.Id).Distinct().Count());
        Assert.Equal(
            all.OrderBy(p => p.LastName).ThenBy(p => p.FirstName).Select(p => p.Id),
            all.Select(p => p.Id));
    }

    [Fact]
    public async Task GetPageAsync_PastTheEnd_ReturnsTheLastPage()
    {
        var result = await _patients.GetPageAsync(false, null, new PageRequest(99, 10));

        Assert.Equal(4, result.Page);
        Assert.Equal(2, result.Count);
    }

    [Theory]
    [InlineData("ada", 1)]            // first name; the archived Ada is left out
    [InlineData("LOVELACE", 1)]       // case-insensitive
    [InlineData("ada love", 1)]       // every word must match
    [InlineData("ada turing", 0)]
    [InlineData("mrn-ada", 1)]        // MRN
    [InlineData("0100", 1)]           // phone
    [InlineData("patient2", 10)]      // Patient20..Patient29
    [InlineData("   ", 32)]           // blank search is no search
    public async Task GetPageAsync_Search_MatchesAcrossAllPages(string search, int expected)
    {
        var result = await _patients.GetPageAsync(false, search, new PageRequest(1, 5));
        Assert.Equal(expected, result.TotalCount);
    }

    [Fact]
    public async Task GetPageAsync_Archived_ListsOnlyArchivedPatients()
    {
        var result = await _patients.GetPageAsync(archived: true, search: "ada", new PageRequest());

        var patient = Assert.Single(result);
        Assert.Equal("Byron", patient.LastName);
    }

    [Theory]
    [InlineData("lovelace", 1)]
    [InlineData("hopper", 1)]
    [InlineData("drhopper", 1)]
    [InlineData("turing", 0)]
    public async Task AppointmentPage_Search_MatchesPatientOrDoctor(string search, int expected)
    {
        var result = await _appointments.GetPageAsync(null, null, null, search, new PageRequest());
        Assert.Equal(expected, result.TotalCount);
    }

    [Fact]
    public async Task AppointmentPage_FiltersStillApply()
    {
        var byDoctor = await _appointments.GetPageAsync(null, _doctorId, null, null, new PageRequest());
        var otherDoctor = await _appointments.GetPageAsync(null, Guid.NewGuid(), null, null, new PageRequest());

        Assert.Equal(1, byDoctor.TotalCount);
        Assert.Equal(0, otherDoctor.TotalCount);
        Assert.Empty(otherDoctor);
        Assert.Equal(1, otherDoctor.TotalPages);
    }
}
