using HospitalMS.Business.Models;
using HospitalMS.Business.Repositories;
using HospitalMS.Business.Services;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Tests.IntegrationTests;

public sealed class PatientNumberTests : IntegrationTestBase
{
    private Task<PatientResponse> CreateAsync(string? number) => new PatientService(new EfRepository<Patient>(Context), Context)
        .CreateAsync(new(number, "Jane", "Doe", new DateTime(1990, 1, 1), "jane@example.test"));

    [Fact]
    public async Task ANumberIsGiven_UnlessTheRecordBringsOne_AndTakenOnesAreSkipped()
    {
        Assert.Equal("MRN-000001", (await CreateAsync(null)).MedicalRecordNumber);
        Assert.Equal("mrn-000003", (await CreateAsync(" mrn-000003 ")).MedicalRecordNumber);
        Assert.Equal("MRN-000004", (await CreateAsync(" ")).MedicalRecordNumber);
    }

    [Fact]
    public async Task TheNumberStartsWithTheChosenPrefix()
    {
        Context.HospitalSettings.Add(new HospitalSetting { Key = HospitalSetting.PatientNumberPrefix, Value = "STA-" });
        await Context.SaveChangesAsync();
        Assert.Equal("STA-000001", (await CreateAsync(null)).MedicalRecordNumber);
    }
}
