using System.Text.RegularExpressions;
using HospitalMS.Business.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace HospitalMS.Business.Sms;

/// <param name="To">In the international form, for example "+263771234567".</param>
/// <param name="Id">The same for every attempt, so that a provider that supports it can drop a repetition.</param>
public sealed record SmsMessage(string To, string Text, Guid Id);

/// <summary>
/// What a provider of text messages has to do. To connect one, implement this in a class of its own, read its key from the
/// configuration and register it before <c>AddHospitalBusinessServices</c>. Nothing else needs to change.
/// </summary>
public interface ISmsSender
{
    bool IsConfigured { get; }

    /// <summary>
    /// Throws <see cref="MessageRefusedException"/> when trying again is pointless, and anything else when it may help.
    /// Neither the text nor the number may be logged.
    /// </summary>
    Task SendAsync(SmsMessage message, CancellationToken cancellationToken = default);
}

public enum SmsProvider
{
    Off,

    /// <summary>Messages become files in a folder. For development and tests only.</summary>
    Folder
}

public sealed record SmsOptions(SmsProvider Provider = SmsProvider.Off, string Folder = "", string? CountryCode = null)
{
    public const string Section = "Sms";

    public static SmsOptions FromConfiguration(IConfiguration configuration, IHostEnvironment environment)
    {
        string? Read(string name) => configuration[$"{Section}:{name}"] is { } v && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;
        static InvalidOperationException Wrong(string name, string problem) => new($"The setting {Section}:{name} {problem}.");

        var provider = SmsProvider.Off;
        if (Read("Provider") is { } text && !(Enum.TryParse(text, ignoreCase: true, out provider) && Enum.IsDefined(provider)))
            throw Wrong("Provider", $"must be one of {string.Join(", ", Enum.GetNames<SmsProvider>())}");
        var code = Read("CountryCode");
        if (code is not null && !Regex.IsMatch(code, @"^\+[1-9][0-9]{0,3}$")) throw Wrong("CountryCode", "must look like +263");
        if (provider == SmsProvider.Off) return new SmsOptions(CountryCode: code);
        if (!environment.IsDevelopment()) throw Wrong("Provider", "may be Folder in development only");
        return new SmsOptions(provider, Read("Folder") ?? throw Wrong("Folder", "is missing"), code);
    }

    /// <summary>
    /// A number as people write it, in the international form; null when it is none. Numbers that start with one zero belong to
    /// the hospital's own country, and can only be used when <see cref="CountryCode"/> says which one that is.
    /// </summary>
    public string? Normalize(string? number)
    {
        var digits = Regex.Replace(number ?? "", @"[\s().\-/]", "");
        if (digits.StartsWith("00", StringComparison.Ordinal)) digits = "+" + digits[2..];
        else if (digits.StartsWith('0') && CountryCode is not null) digits = CountryCode + digits[1..];
        return Regex.IsMatch(digits, @"^\+[1-9][0-9]{6,14}$") ? digits : null;
    }
}

public sealed class SmsSender(SmsOptions options) : ISmsSender
{
    public bool IsConfigured => options.Provider != SmsProvider.Off;

    public async Task SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        if (options.Provider != SmsProvider.Folder) throw new InvalidOperationException("Text messages are not set up.");
        Directory.CreateDirectory(options.Folder);
        await File.WriteAllTextAsync(Path.Combine(options.Folder, $"{message.Id:N}.txt"), $"{message.To}\n{message.Text}", cancellationToken);
    }
}
