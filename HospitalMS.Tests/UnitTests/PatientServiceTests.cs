using HospitalMS.Business.Models;
using HospitalMS.Business.Repositories;
using HospitalMS.Business.Services;
using HospitalMS.Data.Persistence.Entities;
using Moq;

namespace HospitalMS.Tests.UnitTests;

public sealed class PatientServiceTests : UnitTestBase
{
    private Mock<IRepository<Patient>> _repositoryMock = null!;
    private PatientService _service = null!;

    protected override Task OnInitializeAsync()
    {
        _repositoryMock = CreateRepositoryMock<Patient>();
        _service = new PatientService(_repositoryMock.Object);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task GetAllAsync_ReturnsAllPatients()
    {
        var patients = (IReadOnlyList<Patient>)TestFixtures.CreatePatients(3);
        _repositoryMock
            .Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(patients)
            .Verifiable();

        var result = await _service.GetAllAsync();

        Assert.Equal(3, result.Count);
        VerifyAllMocks();
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsNull_WhenPatientNotFound()
    {
        var id = Guid.NewGuid();
        _repositoryMock
            .Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Patient?)null)
            .Verifiable();

        var result = await _service.GetByIdAsync(id);

        Assert.Null(result);
        VerifyAllMocks();
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsPatient_WhenFound()
    {
        var patient = TestFixtures.CreatePatient(firstName: "Jane", lastName: "Doe");
        _repositoryMock
            .Setup(r => r.GetByIdAsync(patient.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(patient)
            .Verifiable();

        var result = await _service.GetByIdAsync(patient.Id);

        Assert.NotNull(result);
        Assert.Equal("Jane", result.FirstName);
        Assert.Equal("Doe", result.LastName);
        VerifyAllMocks();
    }

    [Fact]
    public async Task CreateAsync_AddsAndReturnsPatient()
    {
        var request = new CreatePatientRequest("MRN-001", "Alice", "Smith", new DateTime(1985, 6, 15), "alice@test.com");
        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Patient>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Verifiable();

        var result = await _service.CreateAsync(request);

        Assert.Equal("Alice", result.FirstName);
        Assert.Equal("MRN-001", result.MedicalRecordNumber);
        VerifyAllMocks();
    }

    [Fact]
    public async Task UpdateAsync_ThrowsKeyNotFoundException_WhenPatientNotFound()
    {
        var id = Guid.NewGuid();
        _repositoryMock
            .Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Patient?)null)
            .Verifiable();

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            _service.UpdateAsync(id, new UpdatePatientRequest("A", "B", DateTime.Today, "a@b.com")));

        VerifyAllMocks();
    }

    [Fact]
    public async Task ArchiveAsync_ThrowsKeyNotFoundException_WhenPatientNotFound()
    {
        var id = Guid.NewGuid();
        _repositoryMock
            .Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Patient?)null)
            .Verifiable();

        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.ArchiveAsync(id, null));

        VerifyAllMocks();
    }

    [Fact]
    public async Task ArchiveAsync_MarksPatientArchived_AndNeverDeletes()
    {
        var patient = TestFixtures.CreatePatients(1)[0];
        var adminId = Guid.NewGuid();
        _repositoryMock.Setup(r => r.GetByIdAsync(patient.Id, It.IsAny<CancellationToken>())).ReturnsAsync(patient);
        _repositoryMock.Setup(r => r.UpdateAsync(patient, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask).Verifiable();

        var result = await _service.ArchiveAsync(patient.Id, adminId);

        Assert.True(result.IsArchived);
        Assert.True(patient.IsArchived);
        Assert.Equal(adminId, patient.ArchivedByUserId);
        Assert.NotNull(patient.ArchivedAtUtc);
        _repositoryMock.Verify(r => r.DeleteAsync(It.IsAny<Patient>(), It.IsAny<CancellationToken>()), Times.Never);
        VerifyAllMocks();
    }

    [Fact]
    public async Task GetAllAsync_LeavesOutArchived_UnlessAskedForThem()
    {
        var patients = TestFixtures.CreatePatients(3);
        patients[1].IsArchived = true;
        _repositoryMock.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync((IReadOnlyList<Patient>)patients);

        var active = await _service.GetAllAsync();
        var archived = await _service.GetAllAsync(archived: true);

        Assert.Equal(2, active.Count);
        Assert.DoesNotContain(active, p => p.Id == patients[1].Id);
        Assert.Equal(patients[1].Id, Assert.Single(archived).Id);
    }

    [Fact]
    public async Task RestoreAsync_ClearsArchive_AndUpdateIsRefusedWhileArchived()
    {
        var patient = TestFixtures.CreatePatients(1)[0];
        patient.IsArchived = true;
        _repositoryMock.Setup(r => r.GetByIdAsync(patient.Id, It.IsAny<CancellationToken>())).ReturnsAsync(patient);
        _repositoryMock.Setup(r => r.UpdateAsync(patient, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateAsync(patient.Id,
            new UpdatePatientRequest("A", "B", new DateTime(1990, 1, 1), "a@b.c")));

        var restored = await _service.RestoreAsync(patient.Id);

        Assert.False(restored.IsArchived);
        Assert.Null(patient.ArchivedAtUtc);
    }
}
