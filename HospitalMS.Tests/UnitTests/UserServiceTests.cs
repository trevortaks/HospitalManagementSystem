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

    private static readonly IOptions<LoginLockoutSettings> LockoutOptions =
        Options.Create(new LoginLockoutSettings { MaxFailedAttempts = 3, LockoutMinutes = 15 });

    private UserService CreateService(HospitalDbContext ctx)
        => new(new EfRepository<User>(ctx), ctx, new PasswordHasher(), new JwtTokenProvider(JwtOptions), JwtOptions, LockoutOptions);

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
            service.RegisterAsync(new RegisterRequest("user", "u@test.com", "Passw0rd!", "InvalidRole")));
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
            service.RegisterAsync(new RegisterRequest("taken", "new@test.com", "Passw0rd!", UserRoles.Nurse)));
    }

    [Theory]
    [InlineData("short1")]               // too short
    [InlineData("onlyletters")]          // no digit
    [InlineData("1234567890")]           // no letter
    [InlineData("")]
    public async Task RegisterAsync_ThrowsArgumentException_WhenPasswordIsWeak(string password)
    {
        await using var ctx = CreateContext();
        var service = CreateService(ctx);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.RegisterAsync(new RegisterRequest("weak.user", "w@test.com", password, UserRoles.Patient)));
    }

    [Fact]
    public async Task RegisterAsync_StoresCanonicalRoleSpelling()
    {
        await using var ctx = CreateContext();
        var service = CreateService(ctx);

        var result = await service.RegisterAsync(
            new RegisterRequest("case.user", "c@test.com", "Passw0rd!", "nurse"));

        Assert.Equal(UserRoles.Nurse, result.Role);
    }

    [Fact]
    public async Task EnsureAdminExistsAsync_CreatesAdminOnlyWhenNoneExists()
    {
        await using var ctx = CreateContext();
        var service = CreateService(ctx);

        Assert.True(await service.EnsureAdminExistsAsync("root", "root@test.com", "Passw0rd!"));
        Assert.False(await service.EnsureAdminExistsAsync("root2", "root2@test.com", "Passw0rd!"));

        var admins = ctx.Users.Where(u => u.Role == UserRoles.Admin).Select(u => u.Username).ToList();
        Assert.Equal(["root"], admins);
    }

    [Fact]
    public async Task LoginAsync_LocksAccount_AfterMaxFailedAttempts_EvenForTheRightPassword()
    {
        await using var ctx = CreateContext();
        var service = CreateService(ctx);
        await service.RegisterAsync(new RegisterRequest("lock.me", "l@test.com", "Passw0rd!", UserRoles.Nurse));

        for (var i = 0; i < 2; i++)
        {
            var wrong = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                service.LoginAsync(new LoginRequest("lock.me", "wrong-pass1")));
            Assert.IsNotType<AccountLockedException>(wrong);
        }

        // The third failure locks the account...
        await Assert.ThrowsAsync<AccountLockedException>(() =>
            service.LoginAsync(new LoginRequest("lock.me", "wrong-pass1")));

        // ...and while locked, even the correct password is refused.
        await Assert.ThrowsAsync<AccountLockedException>(() =>
            service.LoginAsync(new LoginRequest("lock.me", "Passw0rd!")));
    }

    [Fact]
    public async Task LoginAsync_Succeeds_AfterLockoutExpires_AndSuccessResetsTheCount()
    {
        await using var ctx = CreateContext();
        var service = CreateService(ctx);
        await service.RegisterAsync(new RegisterRequest("expired.lock", "e@test.com", "Passw0rd!", UserRoles.Nurse));
        var user = ctx.Users.Single(u => u.Username == "expired.lock");
        user.LockoutEndUtc = DateTime.UtcNow.AddMinutes(-1);
        user.FailedLoginCount = 2;
        await ctx.SaveChangesAsync();

        var result = await service.LoginAsync(new LoginRequest("expired.lock", "Passw0rd!"));

        Assert.Equal("expired.lock", result.Username);
        Assert.Equal(0, user.FailedLoginCount);
        Assert.Null(user.LockoutEndUtc);
    }

    [Fact]
    public async Task UnlockAsync_ClearsLockout()
    {
        await using var ctx = CreateContext();
        var service = CreateService(ctx);
        var registered = await service.RegisterAsync(new RegisterRequest("unlock.me", "u2@test.com", "Passw0rd!", UserRoles.Nurse));
        for (var i = 0; i < 3; i++)
            await Assert.ThrowsAnyAsync<UnauthorizedAccessException>(() =>
                service.LoginAsync(new LoginRequest("unlock.me", "wrong-pass1")));

        var summary = await service.UnlockAsync(registered.UserId);

        Assert.Null(summary.LockedUntilUtc);
        Assert.Equal("unlock.me", (await service.LoginAsync(new LoginRequest("unlock.me", "Passw0rd!"))).Username);
    }

    [Fact]
    public async Task LoginAsync_WithEmptyPassword_IsAnOrdinaryFailure()
    {
        await using var ctx = CreateContext();
        var service = CreateService(ctx);
        await service.RegisterAsync(new RegisterRequest("empty.pw", "ep@test.com", "Passw0rd!", UserRoles.Nurse));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.LoginAsync(new LoginRequest("empty.pw", "")));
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
}
