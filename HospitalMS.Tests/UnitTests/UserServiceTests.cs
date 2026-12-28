using HospitalMS.Business.Models;
using HospitalMS.Business.Repositories;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.Extensions.Options;

namespace HospitalMS.Tests.UnitTests;

public sealed class UserServiceTests : IntegrationTestBase
{
    private static readonly IOptions<JwtSettings> JwtOptions = Options.Create(new JwtSettings
    {
        Secret = "UnitTestJwtSecretKeyThatIsLongEnough123",
        Issuer = "Test",
        Audience = "Test",
        ExpiryMinutes = 60
    });

    private UserService CreateService(HospitalDbContext ctx)
        => new(new EfRepository<User>(ctx), ctx, new PasswordHasher(), new JwtTokenProvider(JwtOptions), JwtOptions);

    [Fact]
    public async Task RegisterAsync_CreatesUserAndReturnsToken()
    {
        await using var ctx = CreateContext();
        var service = CreateService(ctx);

        var result = await service.RegisterAsync(
            new RegisterRequest("dr.test", "dr@test.com", "Password1!", UserRoles.Doctor));

        Assert.NotNull(result.Token);
        Assert.Equal("dr.test", result.Username);
        Assert.Equal(UserRoles.Doctor, result.Role);
        Assert.True(result.ExpiresAt > DateTime.UtcNow);
    }

    [Fact]
    public async Task RegisterAsync_ThrowsArgumentException_WhenRoleIsInvalid()
    {
        await using var ctx = CreateContext();
        var service = CreateService(ctx);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.RegisterAsync(new RegisterRequest("user", "u@test.com", "Pass1!Pass1!", "InvalidRole")));
    }

    [Fact]
    public async Task RegisterAsync_ThrowsInvalidOperationException_WhenUsernameAlreadyTaken()
    {
        var existing = TestFixtures.CreateUser(username: "taken");
        Context.Users.Add(existing);
        await Context.SaveChangesAsync();

        await using var ctx = CreateContext();
        var service = CreateService(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RegisterAsync(new RegisterRequest("taken", "new@test.com", "Pass1!Pass1!", UserRoles.Nurse)));
    }

    [Fact]
    public async Task RegisterFirstAdminAsync_AlwaysCreatesAnAdmin_EvenWhenOtherUsersExist()
    {
        Context.Users.Add(TestFixtures.CreateUser(username: "nurse", role: UserRoles.Nurse));
        await Context.SaveChangesAsync();

        await using var ctx = CreateContext();
        var service = CreateService(ctx);
        Assert.True(await service.IsSetupRequiredAsync());

        var result = await service.RegisterFirstAdminAsync(
            new RegisterRequest("boss", "b@test.com", "Password1!", UserRoles.Doctor));

        Assert.Equal(UserRoles.Admin, result.Role);
        Assert.False(await service.IsSetupRequiredAsync());
    }

    [Theory]
    [InlineData(UserRoles.Admin)]
    [InlineData(UserRoles.Nurse)]
    public async Task RegisterFirstAdminAsync_IsRefused_OnceAnAdminExists(string requestedRole)
    {
        await using var ctx = CreateContext();
        var service = CreateService(ctx);
        await service.RegisterFirstAdminAsync(new RegisterRequest("boss", "b@test.com", "Password1!", UserRoles.Admin));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.RegisterFirstAdminAsync(new RegisterRequest("intruder", "i@test.com", "Password1!", requestedRole)));
        Assert.DoesNotContain(await service.GetAllAsync(), u => u.Username == "intruder");
    }

    [Fact]
    public async Task LoginAsync_ThrowsUnauthorizedAccessException_WhenUserNotFound()
    {
        await using var ctx = CreateContext();
        var service = CreateService(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.LoginAsync(new LoginRequest("nobody", "pass")));
    }

    [Fact]
    public async Task LoginAsync_ThrowsUnauthorizedAccessException_WhenPasswordIsWrong()
    {
        var hasher = new PasswordHasher();
        var existing = TestFixtures.CreateUser(username: "doctor1");
        existing.PasswordHash = hasher.HashPassword("CorrectPass!");
        Context.Users.Add(existing);
        await Context.SaveChangesAsync();

        await using var ctx = CreateContext();
        var service = CreateService(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.LoginAsync(new LoginRequest("doctor1", "WrongPass!")));
    }

    [Fact]
    public async Task LoginAsync_ReturnsToken_WithCorrectCredentials()
    {
        var hasher = new PasswordHasher();
        var existing = TestFixtures.CreateUser(username: "nurse1", role: UserRoles.Nurse);
        existing.PasswordHash = hasher.HashPassword("CorrectPass!");
        Context.Users.Add(existing);
        await Context.SaveChangesAsync();

        await using var ctx = CreateContext();
        var service = CreateService(ctx);

        var result = await service.LoginAsync(new LoginRequest("nurse1", "CorrectPass!"));

        Assert.NotNull(result.Token);
        Assert.Equal("nurse1", result.Username);
        Assert.Equal(UserRoles.Nurse, result.Role);
    }

    [Fact]
    public async Task ToggleActiveAsync_DeactivatesActiveUser()
    {
        var user = TestFixtures.CreateUser(username: "dr.toggle", role: UserRoles.Doctor);
        Context.Users.Add(user);
        await Context.SaveChangesAsync();

        await using var ctx = CreateContext();
        var service = CreateService(ctx);

        var result = await service.ToggleActiveAsync(user.Id);

        Assert.False(result.IsActive);
        Assert.Equal(user.Id, result.Id);
    }

    [Fact]
    public async Task ToggleActiveAsync_ReactivatesInactiveUser()
    {
        var user = TestFixtures.CreateUser(username: "dr.inactive", role: UserRoles.Doctor);
        user.IsActive = false;
        Context.Users.Add(user);
        await Context.SaveChangesAsync();

        await using var ctx = CreateContext();
        var service = CreateService(ctx);

        var result = await service.ToggleActiveAsync(user.Id);

        Assert.True(result.IsActive);
    }

    [Fact]
    public async Task ToggleActiveAsync_Throws_WhenUserNotFound()
    {
        await using var ctx = CreateContext();
        var service = CreateService(ctx);

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => service.ToggleActiveAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetStaffAsync_ListsActiveStaffOnly_WithDisplayNames()
    {
        var doctor = TestFixtures.CreateUser(username: "doc", role: UserRoles.Doctor);
        (doctor.FirstName, doctor.LastName) = ("Ada", "Moyo");
        var nurse = TestFixtures.CreateUser(username: "nina", role: UserRoles.Nurse);
        (nurse.FirstName, nurse.LastName) = (null, null);
        var inactive = TestFixtures.CreateUser(username: "gone", role: UserRoles.Doctor);
        inactive.IsActive = false;
        Context.Users.AddRange(doctor, nurse, inactive, TestFixtures.CreateUser(username: "pat", role: UserRoles.Patient));
        await Context.SaveChangesAsync();

        await using var ctx = CreateContext();
        var staff = await CreateService(ctx).GetStaffAsync();

        Assert.Equal(["Ada Moyo", "nina"], staff.Select(s => s.Name));
    }

    [Fact]
    public async Task RegisterAsync_LinksAPatientAccountToItsRecord_Once()
    {
        var patient = TestFixtures.CreatePatient();
        Context.Patients.Add(patient);
        await Context.SaveChangesAsync();

        await using var ctx = CreateContext();
        var service = CreateService(ctx);
        var result = await service.RegisterAsync(new RegisterRequest(
            "pat", "p@test.com", "Password1!", UserRoles.Patient, $" {patient.MedicalRecordNumber} "));

        Assert.Equal(patient.Id, (await ctx.Users.FindAsync(result.UserId))!.LinkedPatientId);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RegisterAsync(new RegisterRequest(
            "pat2", "p2@test.com", "Password1!", UserRoles.Patient, patient.MedicalRecordNumber)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("unknown")]
    public async Task RegisterAsync_RefusesAPatientAccount_WithoutAKnownRecord(string? mrn)
    {
        await using var ctx = CreateContext();
        await Assert.ThrowsAsync<ArgumentException>(() => CreateService(ctx).RegisterAsync(
            new RegisterRequest("pat", "p@test.com", "Password1!", UserRoles.Patient, mrn)));
    }
}
