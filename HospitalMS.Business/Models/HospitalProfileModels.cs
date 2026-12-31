using HospitalMS.Common.Money;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Business.Models;

/// <summary>The hospital's name, address and currency, as pages and documents show them.</summary>
/// <param name="Version">Which saved profile this is; 0 when none has been saved yet.</param>
public sealed record HospitalIdentity(
    long Version, string Name, string? TradingName = null, string? PhysicalAddress = null, string? PostalAddress = null,
    string? Phone = null, string? Email = null, string? Website = null, string? RegistrationNumber = null, string? TaxNumber = null,
    string? DocumentFooter = null, string? Currency = null, bool HasLogo = false)
{
    /// <summary>What every page and document showed before profiles existed: the program's own name, and amounts without a currency.</summary>
    public static readonly HospitalIdentity Default = new(0, HospitalProfile.DefaultName);

    public static HospitalIdentity From(HospitalProfile? p) => p is null ? Default : new(
        p.Id, p.Name, p.TradingName, p.PhysicalAddress, p.PostalAddress, p.Phone, p.Email, p.Website,
        p.RegistrationNumber, p.TaxNumber, p.DocumentFooter, p.Currency, p.LogoFile is not null);

    public string Money(decimal amount) => HospitalCurrency.Format(amount, Currency);
}

/// <summary>Whether the hospital's currency can still be chosen.</summary>
public static class CurrencyChange
{
    /// <summary>There are no amounts yet.</summary>
    public const string Free = "Free";

    /// <summary>There are amounts without a currency. Someone has to say that they are in the chosen one; none is converted.</summary>
    public const string NeedsConfirmation = "NeedsConfirmation";

    /// <summary>Invoices, payments or purchase orders were made in the current currency.</summary>
    public const string Locked = "Locked";
}

public sealed record HospitalProfileResponse(
    HospitalIdentity Identity, string DateFormat, string TimeFormat, string CurrencyChange, DateTime? UpdatedAtUtc, string? UpdatedByName);

/// <param name="Version">The version the page showed, so that nobody's change is overwritten unseen.</param>
/// <param name="Logo">A new PNG or JPEG; null keeps the present one.</param>
/// <param name="ConfirmCurrency">The amounts recorded so far are already in the chosen currency.</param>
public sealed record UpdateHospitalProfileRequest(
    long Version, string? Name, string? TradingName = null, string? PhysicalAddress = null, string? PostalAddress = null,
    string? Phone = null, string? Email = null, string? Website = null, string? RegistrationNumber = null, string? TaxNumber = null,
    string? DocumentFooter = null, string? Currency = null, string? DateFormat = null, string? TimeFormat = null,
    byte[]? Logo = null, bool RemoveLogo = false, bool ConfirmCurrency = false);

/// <summary>
/// The hospital's rules for appointments. The booking horizon and the two notices are for patients who use the
/// portal; staff may book and change appointments as before.
/// </summary>
/// <param name="DurationMinutes">The length of a new appointment unless another one is chosen.</param>
/// <param name="SlotMinutes">The length of a slot of doctors whose schedule does not set one.</param>
public sealed record AppointmentPolicy(
    int DurationMinutes = 30, int BookingHorizonDays = 180, int CancellationNoticeHours = 2, int RescheduleNoticeHours = 2, int SlotMinutes = 30)
{
    public static readonly AppointmentPolicy Default = new();
}

/// <param name="Previous">What the page showed, so that nobody's change is overwritten unseen.</param>
public sealed record UpdateAppointmentPolicyRequest(AppointmentPolicy Policy, AppointmentPolicy Previous);

/// <summary>What the numbers of new patients start with.</summary>
public sealed record PatientNumberSetting(string Prefix);

/// <param name="Previous">What the page showed, so that nobody's change is overwritten unseen.</param>
public sealed record UpdatePatientNumberRequest(string? Prefix, string? Previous);
