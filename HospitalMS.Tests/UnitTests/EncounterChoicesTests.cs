using HospitalMS.Business.Services;
using HospitalMS.Data.Persistence;

namespace HospitalMS.Tests.UnitTests;

public sealed class EncounterChoicesTests : IntegrationTestBase
{
    private readonly Guid _patientId = Guid.NewGuid();

    protected override async Task SeedAsync(HospitalDbContext context)
    {
        var doctor = TestFixtures.CreateUser(role: "Doctor");
        var other = TestFixtures.CreatePatient();
        context.AddRange(doctor, other, TestFixtures.CreatePatient(id: _patientId));
        void Add(Guid patientId, int day, bool closed)
        {
            var encounter = TestFixtures.CreateEncounter(patientId: patientId, attendingDoctorId: doctor.Id);
            encounter.StartedAtUtc = new DateTime(2026, 1, day, 0, 0, 0, DateTimeKind.Utc);
            encounter.IsClosed = closed;
            context.Add(encounter);
        }
        Add(_patientId, 1, closed: false);
        Add(_patientId, 2, closed: false);
        Add(_patientId, 3, closed: true);
        Add(other.Id, 4, closed: false);
        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task GetChoicesAsync_ListsOnlyThatPatient_OpenFirstThenNewest()
    {
        var choices = await TestServices.Encounters(Context).GetChoicesAsync(_patientId);

        Assert.Equal([2, 1, 3], choices.Select(c => c.StartedAtUtc.Day));
        Assert.Equal([false, false, true], choices.Select(c => c.IsClosed));
        Assert.All(choices, c => Assert.NotEmpty(c.DoctorName));
    }
}
