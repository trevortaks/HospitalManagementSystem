using HospitalMS.Business.Models;
using HospitalMS.Common.Time;

namespace HospitalMS.Web.Models;

/// <summary>The Settings page. A form that was refused comes back as it was typed, with the reason.</summary>
public sealed record SettingsPage(
    TimeZonePage Zone, HospitalProfileResponse Profile, HospitalProfileForm ProfileForm, string? ProfileError,
    AppointmentPolicy Rules, AppointmentPolicy RulesForm, string? RulesError,
    string PatientPrefix);

public sealed class HospitalProfileForm
{
    public long Version { get; set; }
    public string? Name { get; set; }
    public string? TradingName { get; set; }
    public string? PhysicalAddress { get; set; }
    public string? PostalAddress { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Website { get; set; }
    public string? RegistrationNumber { get; set; }
    public string? TaxNumber { get; set; }
    public string? DocumentFooter { get; set; }
    public string? Currency { get; set; }
    public string? DateFormat { get; set; }
    public string? TimeFormat { get; set; }
    public IFormFile? Logo { get; set; }
    public bool RemoveLogo { get; set; }
    public bool ConfirmCurrency { get; set; }

    public static HospitalProfileForm From(HospitalProfileResponse saved)
    {
        var i = saved.Identity;
        return new()
        {
            Version = i.Version, Name = i.Name, TradingName = i.TradingName, PhysicalAddress = i.PhysicalAddress, PostalAddress = i.PostalAddress,
            Phone = i.Phone, Email = i.Email, Website = i.Website, RegistrationNumber = i.RegistrationNumber, TaxNumber = i.TaxNumber,
            DocumentFooter = i.DocumentFooter, Currency = i.Currency, DateFormat = saved.DateFormat, TimeFormat = saved.TimeFormat
        };
    }

    public UpdateHospitalProfileRequest ToRequest(byte[]? logo) => new(
        Version, Name, TradingName, PhysicalAddress, PostalAddress, Phone, Email, Website, RegistrationNumber, TaxNumber,
        DocumentFooter, Currency, DateFormat, TimeFormat, logo, RemoveLogo, ConfirmCurrency);

    /// <summary>The choices with an example, which says more than "MM/dd/yyyy".</summary>
    public static IEnumerable<(string Format, string Example)> Dates(DateTime now) => HospitalClock.DateFormats.Select(f => (f, now.ToString(f)));
    public static IEnumerable<(string Format, string Example)> Times(DateTime now) => HospitalClock.TimeFormats.Select(f => (f, now.ToString(f)));
}
