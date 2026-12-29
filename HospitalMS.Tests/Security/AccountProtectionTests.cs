using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using HospitalMS.Business;
using HospitalMS.Business.Email;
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

/// <summary>
/// Hashes made by BCrypt.Net-Core 1.6.0, which the application used before, for passwords invented for this test.
/// Existing accounts have such hashes, so they must keep working whatever library is used.
/// </summary>
public sealed class LegacyPasswordHashTests : IntegrationTestBase
{
    public static TheoryData<string, string> Hashes => new()
    {
        { "Synthetic-legacy-1", "$2b$10$qgaUbDpjSsObKK/LyavKUej6bUDFqreEPkn1BWtN.iZQdXezYCEue" },
        { "Pässwörd-Ünïcode-✓", "$2b$10$y1S9wGxCRuNmfwXF4Ijr5ecPrT7jxe8X3X6CmcHSf9VPPMKwXcrJm" },
        { "  spaces kept  ", "$2b$10$1P5jNBnFy0.2VYbcrL0RB.VN0CLg4o2WQPcxIpgW2IJVTRqFXtswC" },
        { new string('x', 71) + "y", "$2b$10$3mBAGOl/AMKyWcn94Hct6eatbRr6c4eUKru4gvC3V2FTxPVmX1RXO" }, // the longest that counts
        { new string('é', 36), "$2b$10$FXxlbAHW/eJNogJOosSD3uoBfr5T3OUVPxYlQm8zW9OQIxcU/sWK2" },
        { new string('z', 80), "$2b$10$Uv1obctQMXER.nN9LoDPuOmnfoNg2zXAQ.Sq2TiJYruANhgJFMFZ." }, // from before there was a limit
        { "Synthetic-legacy-1", "$2b$04$Ou20DAzUU3O.kyRcfRlz0OMvgD.SUi.PSjmlu5TWEer39zZTU0dsC" }, // another cost
        { "Synthetic-legacy-1", "$2a$04$Ou20DAzUU3O.kyRcfRlz0OMvgD.SUi.PSjmlu5TWEer39zZTU0dsC" },
        { "Synthetic-legacy-1", "$2y$04$Ou20DAzUU3O.kyRcfRlz0OMvgD.SUi.PSjmlu5TWEer39zZTU0dsC" }
    };

    [Theory]
    [MemberData(nameof(Hashes))]
    public async Task ExistingAccounts_SignIn_AndTheirHashStaysAsItIs(string password, string hash)
    {
        var user = TestFixtures.CreateUser(username: "legacy", role: UserRoles.Nurse);
        user.PasswordHash = hash;
        Context.Users.Add(user);
        await Context.SaveChangesAsync();
        await using var context = CreateContext();
        var options = Options.Create(new JwtSettings { Secret = "test-only-secret-of-at-least-32-characters", Issuer = "test", Audience = "test" });
        var service = new UserService(new EfRepository<User>(context), context, new PasswordHasher(), new JwtTokenProvider(options), options);

        Assert.NotEmpty((await service.LoginAsync(new("legacy", password))).Token);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.LoginAsync(new("legacy", "q" + password)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.LoginAsync(new("nobody", password)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.LoginAsync(new("legacy", "")));

        await using var after = CreateContext();
        Assert.Equal(hash, (await after.Users.FindAsync(user.Id))!.PasswordHash);
    }

    [Fact]
    public void NewHashes_AreStandard_SoThatAnEarlierReleaseReadsThemToo() =>
        Assert.Matches(@"^\$2[ab]\$1\d\$[./A-Za-z0-9]{53}$", new PasswordHasher().HashPassword("Synthetic-new-1"));
}

public sealed class AccountSettingsTests
{
    private static readonly IHostEnvironment Production = new HostingEnvironment { EnvironmentName = Environments.Production };
    private static readonly IHostEnvironment Development = new HostingEnvironment { EnvironmentName = Environments.Development };

    private static AccountOptions Read(IHostEnvironment environment, params string[] settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            settings.Select(s => s.Split('=', 2)).ToDictionary(s => s[0], s => (string?)s[1])).Build();
        return AccountOptions.FromConfiguration(configuration, environment, EmailOptions.FromConfiguration(configuration, environment));
    }

    private static readonly string[] Smtp = ["Email:Provider=Smtp", "Email:From=no-reply@hospital.example", "Email:Host=mail.example", "Accounts:SiteUrl=https://hospital.example"];

    [Fact]
    public void WithoutSettings_NothingIsOffered()
    {
        // Empty values are what Docker Compose passes on for settings that are not in .env.
        foreach (var options in new[] { Read(Production), Read(Production, "Email:Provider=", "Accounts:MfaKey=", "Accounts:EmailVerification=", "Accounts:ResetMinutes=") })
        {
            Assert.False(options.EmailReady);
            Assert.Null(options.MfaKey);
            Assert.Equal(EmailVerification.Off, options.Verification);
            Assert.Equal(TimeSpan.FromHours(1), options.ResetLifetime);
        }
    }

    [Fact]
    public void CompleteSettings_AreAccepted_AndLinksHideTheirSecretFromServers()
    {
        var options = Read(Production, [.. Smtp, "Accounts:EmailVerification=Required", "Accounts:ResetMinutes=15", $"Accounts:MfaKey={Convert.ToBase64String(new byte[32])}"]);
        Assert.True(options.EmailReady);
        Assert.Equal(TimeSpan.FromMinutes(15), options.ResetLifetime);
        Assert.Equal("https://hospital.example/auth/reset-password#abc", options.Link("/auth/reset-password", "abc"));
    }

    [Theory]
    [InlineData("Email:Provider=Pigeon")]
    [InlineData("Email:Provider=7")]
    [InlineData("Email:Provider=Smtp")] // the rest is missing
    [InlineData("Email:From=nobody", "Email:Host=mail.example", "Email:Provider=Smtp")]
    [InlineData("Email:Provider=Folder", "Email:From=a@b.example", "Email:Folder=/tmp/x", "Accounts:SiteUrl=https://b.example")] // working links in files
    [InlineData("Accounts:SiteUrl=http://hospital.example")]
    [InlineData("Accounts:SiteUrl=hospital.example")]
    [InlineData("Accounts:EmailVerification=Required")] // without email nobody could confirm
    [InlineData("Accounts:EmailVerification=Sometimes")]
    [InlineData("Accounts:ResetMinutes=0")]
    [InlineData("Accounts:ResetMinutes=many")]
    [InlineData("Accounts:MfaKey=short")]
    [InlineData("Accounts:MfaKey=c2hvcnQ=")]
    public void Mistakes_StopTheStart(params string[] settings) =>
        Assert.Throws<InvalidOperationException>(() => Read(Production, settings));

    [Fact]
    public void UnencryptedMail_IsForDevelopmentOnly()
    {
        Assert.Throws<InvalidOperationException>(() => Read(Production, [.. Smtp, "Email:Security=None"]));
        Assert.True(Read(Development, [.. Smtp, "Email:Security=None"]).EmailReady);
        Assert.Throws<InvalidOperationException>(() => Read(Production, [.. Smtp[..3]])); // email without the site's address
    }
}

public sealed class SecretBoxTests
{
    [Fact]
    public void OnlyTheSameKeyAndOwner_OpenIt()
    {
        byte[] key = RandomNumberGenerator.GetBytes(32), secret = RandomNumberGenerator.GetBytes(20);
        var owner = Guid.NewGuid();
        var box = SecretBox.Seal(key, secret, owner);

        Assert.Equal(secret, SecretBox.Open(key, box, owner));
        Assert.NotEqual(box, SecretBox.Seal(key, secret, owner));
        Assert.Null(SecretBox.Open(key, box, Guid.NewGuid()));
        Assert.Null(SecretBox.Open(RandomNumberGenerator.GetBytes(32), box, owner));
        Assert.Null(SecretBox.Open(key, "not a box", owner));
        Assert.Null(SecretBox.Open(key, "", owner));
    }
}

public sealed class SmtpTests
{
    private static EmailOptions To(int port, SmtpSecurity security) =>
        new(EmailProvider.Smtp, "Hospital <no-reply@hospital.example>", "127.0.0.1", port, security);

    private static readonly EmailMessage Message = new("jane@patients.example", "Choose a new password: St Anne's", "Line one\nLine two");

    [Fact]
    public async Task AMessage_ReachesTheServer()
    {
        using var server = new TestSmtpServer();
        await new EmailSender(To(server.Port, SmtpSecurity.None)).SendAsync(Message);
        var received = await server.Received.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Contains("RCPT TO:<jane@patients.example>", received);
        Assert.Contains("MAIL FROM:<no-reply@hospital.example>", received);
        Assert.Contains("Subject: Choose a new password: St Anne's", received);
        Assert.Contains("Line two", received);
    }

    [Fact]
    public async Task WithoutEncryption_NothingIsSent()
    {
        using var server = new TestSmtpServer(); // offers no STARTTLS
        await Assert.ThrowsAsync<NotSupportedException>(() => new EmailSender(To(server.Port, SmtpSecurity.StartTls)).SendAsync(Message));
        Assert.False(server.Received.IsCompletedSuccessfully);
    }

    /// <summary>Takes one message on this computer and passes nothing on.</summary>
    private sealed class TestSmtpServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

        public TestSmtpServer()
        {
            _listener.Start();
            Received = ServeAsync();
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
        public Task<string> Received { get; }
        public void Dispose() => _listener.Stop();

        private async Task<string> ServeAsync()
        {
            using var client = await _listener.AcceptTcpClientAsync();
            using var reader = new StreamReader(client.GetStream(), Encoding.UTF8);
            await using var writer = new StreamWriter(client.GetStream(), new UTF8Encoding(false)) { NewLine = "\r\n", AutoFlush = true };
            var log = new StringBuilder();
            await writer.WriteLineAsync("220 test");
            while (await reader.ReadLineAsync() is { } line)
            {
                log.AppendLine(line);
                if (line == "DATA")
                {
                    await writer.WriteLineAsync("354 go on");
                    while (await reader.ReadLineAsync() is { } text && text != ".") log.AppendLine(text);
                    await writer.WriteLineAsync("250 taken");
                    return log.ToString();
                }
                await writer.WriteLineAsync("250 ok");
            }
            throw new IOException("The client left without a message.");
        }
    }
}
