using HospitalMS.Common.Auth;

namespace HospitalMS.Tests.UnitTests;

public sealed class JwtSecretGuardTests
{
    [Theory]
    [InlineData("ChangeThisJwtSecretInProduction1234567890")]
    [InlineData("DevelopmentOnlyJwtSecret-NotForProduction-0123456789")]
    [InlineData("")]
    [InlineData(null)]
    public void EnsureSafe_Throws_OutsideDevelopment_ForMissingOrPublishedSecrets(string? secret)
    {
        Assert.Throws<InvalidOperationException>(() => JwtSecretGuard.EnsureSafe(secret, isDevelopment: false));
    }

    [Fact]
    public void EnsureSafe_AllowsPublishedSecret_InDevelopment()
    {
        JwtSecretGuard.EnsureSafe("DevelopmentOnlyJwtSecret-NotForProduction-0123456789", isDevelopment: true);
    }

    [Fact]
    public void EnsureSafe_AllowsOwnSecret_OutsideDevelopment()
    {
        JwtSecretGuard.EnsureSafe("a-real-random-secret-that-nobody-else-knows-42", isDevelopment: false);
    }
}
