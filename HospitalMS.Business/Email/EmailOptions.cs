using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace HospitalMS.Business.Email;

public enum EmailProvider
{
    /// <summary>Nothing is sent, and what needs email is not offered.</summary>
    Off,
    Smtp,

    /// <summary>Messages become files in a folder. For development and tests only, as they contain working links.</summary>
    Folder
}

public enum SmtpSecurity
{
    StartTls,
    Tls,

    /// <summary>For a local test server; refused in production.</summary>
    None
}

/// <summary>How email leaves the application. Checked when it starts, so that a mistake shows at once and not when someone forgot a password.</summary>
public sealed record EmailOptions(
    EmailProvider Provider = EmailProvider.Off, string From = "", string Host = "", int Port = 587, SmtpSecurity Security = SmtpSecurity.StartTls,
    string? Username = null, string? Password = null, string Folder = "")
{
    public const string Section = "Email";

    /// <summary>Never the password, wherever this ends up.</summary>
    public override string ToString() => $"{Provider} {Host}:{Port}";

    public static EmailOptions FromConfiguration(IConfiguration configuration, IHostEnvironment environment)
    {
        string? Read(string name) => configuration[$"{Section}:{name}"] is { } v && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;
        T Choice<T>(string name, T otherwise) where T : struct, Enum =>
            Read(name) is not { } value ? otherwise
            : Enum.TryParse<T>(value, ignoreCase: true, out var choice) && Enum.IsDefined(choice) ? choice
            : throw Wrong(name, $"must be one of {string.Join(", ", Enum.GetNames<T>())}");

        var provider = Choice("Provider", EmailProvider.Off);
        if (provider == EmailProvider.Off) return new EmailOptions();

        var from = Read("From") ?? throw Wrong("From", "is missing");
        if (!MimeKit.MailboxAddress.TryParse(from, out _)) throw Wrong("From", "is not an email address");

        if (provider == EmailProvider.Folder)
        {
            if (!environment.IsDevelopment()) throw Wrong("Provider", "may be Folder in development only");
            return new EmailOptions(provider, from, Folder: Read("Folder") ?? throw Wrong("Folder", "is missing"));
        }

        var security = Choice("Security", SmtpSecurity.StartTls);
        if (security == SmtpSecurity.None && !environment.IsDevelopment()) throw Wrong("Security", "may be None in development only");
        var port = 587;
        if (Read("Port") is { } text && (!int.TryParse(text, out port) || port is < 1 or > 65535)) throw Wrong("Port", "is not a port number");
        return new EmailOptions(provider, from, Read("Host") ?? throw Wrong("Host", "is missing"), port, security, Read("Username"), configuration[$"{Section}:Password"]);
    }

    private static InvalidOperationException Wrong(string name, string problem) => new($"The setting {Section}:{name} {problem}.");
}
