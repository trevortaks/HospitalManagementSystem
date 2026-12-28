using HospitalMS.Business;
using HospitalMS.Business.Models;
using HospitalMS.Business.Repositories;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;

namespace HospitalMS.Tests.Security;

public sealed class JwtSecretTests
{
    [Fact]
    public void MissingSecret_StopsTheApplication_OutsideDevelopment() =>
        Assert.Throws<InvalidOperationException>(() => JwtSecret.EnsureUsable(Settings.With(), Settings.Production));

    [Fact]
    public void MissingSecret_IsRandom_InDevelopment()
    {
        var first = Settings.With();
        var second = Settings.With();
        JwtSecret.EnsureUsable(first, Settings.Development);
        JwtSecret.EnsureUsable(second, Settings.Development);

        Assert.True(first[JwtSecret.SettingName]!.Length >= 32);
        Assert.NotEqual(first[JwtSecret.SettingName], second[JwtSecret.SettingName]);
    }

    [Fact]
    public void PublishedSecret_IsRefusedEverywhere()
    {
        var configuration = Settings.With((JwtSecret.SettingName, "ChangeThisJwtSecretToAStrongRandomValue1234567890"));
        Assert.Throws<InvalidOperationException>(() => JwtSecret.EnsureUsable(configuration, Settings.Production));
        Assert.Throws<InvalidOperationException>(() => JwtSecret.EnsureUsable(configuration, Settings.Development));
    }

    [Fact]
    public void SettingsFiles_ContainNoSecret()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root!.FullName, "Directory.Packages.props"))) root = root.Parent;

        var files = new[] { "HospitalMS.API", "HospitalMS.Web" }
            .SelectMany(project => Directory.GetFiles(Path.Combine(root.FullName, project), "appsettings*.json"))
            .ToArray();
        Assert.NotEmpty(files);
        Assert.All(files, file =>
        {
            var configuration = new ConfigurationBuilder().AddJsonFile(file).Build();
            Assert.Null(configuration[JwtSecret.SettingName]);
            Assert.Null(configuration[AdminSetupGate.SettingName]);
        });
    }
}

public sealed class AdminSetupGateTests
{
    [Theory]
    [InlineData("the-token", true)]
    [InlineData("wrong", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void ConfiguredToken_MustMatch(string? token, bool allowed)
    {
        var configuration = Settings.With((AdminSetupGate.SettingName, "the-token"));
        Assert.Equal(allowed, new AdminSetupGate(configuration, Settings.Production).Allows(token));
        Assert.Equal(allowed, new AdminSetupGate(configuration, Settings.Development).Allows(token));
    }

    [Fact]
    public void WithoutConfiguredToken_OnlyDevelopmentMaySetUp()
    {
        Assert.False(new AdminSetupGate(Settings.With(), Settings.Production).Allows(""));
        Assert.True(new AdminSetupGate(Settings.With(), Settings.Development).Allows(null));
    }
}

public sealed class AccountRulesTests : IntegrationTestBase
{
    private const string Password = "a-long-password";

    private UserService CreateService()
    {
        var options = Options.Create(new JwtSettings
        {
            Secret = "test-only-secret-of-at-least-32-characters", Issuer = "test", Audience = "test"
        });
        return new UserService(new EfRepository<User>(Context), Context, new PasswordHasher(), new JwtTokenProvider(options), options);
    }

    [Theory]
    [InlineData("ab", "a@test.com", Password)]
    [InlineData("two words", "a@test.com", Password)]
    [InlineData("alice", "not-an-email", Password)]
    [InlineData("alice", "a@test.com", "short")]
    [InlineData("alice", "a@test.com", "alice-1234567")]
    [InlineData(null, null, null)]
    public void BadDetails_AreRefused(string? username, string? email, string? password) =>
        Assert.Throws<ArgumentException>(() => AccountRules.Check(username, email, password));

    [Fact]
    public void PasswordLongerThanBCryptReads_IsRefused() =>
        Assert.Throws<ArgumentException>(() => AccountRules.Check("alice", "a@test.com", new string('é', 37)));

    [Fact]
    public async Task SignUp_CreatesAPatientWithoutARecord()
    {
        await CreateService().SignUpPatientAsync(new PatientSignUpRequest("alice", "a@test.com", Password));

        var user = Assert.Single(Context.Users);
        Assert.Equal(UserRoles.Patient, user.Role);
        Assert.Null(user.LinkedPatientId);
        Assert.NotEqual(Password, user.PasswordHash);
    }

    [Fact]
    public async Task SignUp_RefusesATakenUsername_WhateverItsCase()
    {
        var service = CreateService();
        await service.SignUpPatientAsync(new PatientSignUpRequest("alice", "a@test.com", Password));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SignUpPatientAsync(new PatientSignUpRequest("ALICE", "b@test.com", Password)));
    }

    [Fact]
    public async Task LastActiveAdmin_CannotBeDeactivated()
    {
        var first = TestFixtures.CreateUser(role: UserRoles.Admin);
        var second = TestFixtures.CreateUser(role: UserRoles.Admin);
        Context.Users.AddRange(first, second);
        await Context.SaveChangesAsync();
        var service = CreateService();

        Assert.False((await service.ToggleActiveAsync(first.Id)).IsActive);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ToggleActiveAsync(second.Id));
        Assert.True((await service.ToggleActiveAsync(first.Id)).IsActive);
    }
}

file static class Settings
{
    public static readonly IHostEnvironment Production = new HostingEnvironment { EnvironmentName = Environments.Production };
    public static readonly IHostEnvironment Development = new HostingEnvironment { EnvironmentName = Environments.Development };

    public static IConfiguration With(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.ToDictionary(v => v.Key, v => (string?)v.Value)).Build();
}
