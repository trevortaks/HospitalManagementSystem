using HospitalMS.Business.Repositories;
using HospitalMS.Business.Services;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Tests.IntegrationTests;

public sealed class PatientSearchTests : IntegrationTestBase
{
    protected override async Task SeedAsync(HospitalDbContext context)
    {
        var jane = TestFixtures.CreatePatient(medicalRecordNumber: "ZX-001");
        jane.PhoneNumber = "+263772123456";
        context.Patients.AddRange(jane, TestFixtures.CreatePatient(medicalRecordNumber: "ZX-002", firstName: "John"));
        context.Patients.AddRange(TestFixtures.CreatePatients(25));
        await context.SaveChangesAsync();
    }

    [Theory]
    [InlineData("jan", 1)]
    [InlineData("DOE", 2)]
    [InlineData("doe jane", 1)]
    [InlineData("zx-002", 1)]
    [InlineData("+26377", 1)]
    [InlineData("nobody", 0)]
    [InlineData("  ", 0)]
    [InlineData(null, 0)]
    [InlineData("patient", 20)]
    public async Task SearchAsync_MatchesEveryWord_AndLimitsResults(string? term, int expected)
    {
        var results = await new PatientService(new EfRepository<Patient>(Context), Context).SearchAsync(term);

        Assert.Equal(expected, results.Count);
    }
}
