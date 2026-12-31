using System.Globalization;
using System.Net.Mail;
using HospitalMS.Business.Models;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Money;
using HospitalMS.Common.Storage;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public interface IHospitalSettingsService
{
    Task<TimeZoneSettingResponse> GetTimeZoneAsync(CancellationToken cancellationToken = default);
    Task<TimeZoneSettingResponse> SetTimeZoneAsync(UpdateTimeZoneRequest request, CancellationToken cancellationToken = default);

    Task<HospitalProfileResponse> GetProfileAsync(CancellationToken cancellationToken = default);
    Task<HospitalProfileResponse> SetProfileAsync(UpdateHospitalProfileRequest request, CancellationToken cancellationToken = default);

    /// <summary>The logo of a saved profile, also of an earlier one; null when it had none.</summary>
    Task<(Stream Content, string ContentType)?> OpenLogoAsync(long version, CancellationToken cancellationToken = default);

    Task<AppointmentPolicy> GetAppointmentPolicyAsync(CancellationToken cancellationToken = default);
    Task<AppointmentPolicy> SetAppointmentPolicyAsync(UpdateAppointmentPolicyRequest request, CancellationToken cancellationToken = default);

    Task<PatientNumberSetting> GetPatientNumberAsync(CancellationToken cancellationToken = default);
    Task<PatientNumberSetting> SetPatientNumberAsync(UpdatePatientNumberRequest request, CancellationToken cancellationToken = default);

    Task<FinancePolicy> GetFinancePolicyAsync(CancellationToken cancellationToken = default);
    Task<FinancePolicy> SetFinancePolicyAsync(UpdateFinancePolicyRequest request, CancellationToken cancellationToken = default);
}

public sealed class HospitalSettingsService(
    HospitalDbContext dbContext, HospitalConfig config, IFileStorageService files, SchedulingOptions scheduling,
    ICurrentUser currentUser) : IHospitalSettingsService
{
    public async Task<TimeZoneSettingResponse> GetTimeZoneAsync(CancellationToken cancellationToken = default)
    {
        var saved = await dbContext.HospitalSettings.AsNoTracking().Where(s => s.Key == HospitalSetting.TimeZone)
            .Select(s => new { s.Value, s.UpdatedAtUtc, s.UpdatedByUser!.Username, s.UpdatedByUser.FirstName, s.UpdatedByUser.LastName })
            .FirstOrDefaultAsync(cancellationToken);
        var name = $"{saved?.FirstName} {saved?.LastName}".Trim();
        return new(config.Clock.ZoneName, saved?.Value, config.ServerDefault.ZoneName,
            saved?.UpdatedAtUtc, name.Length > 0 ? name : saved?.Username);
    }

    /// <summary>Changes how times are shown and read. Appointments keep their moment; no other record is changed.</summary>
    public async Task<TimeZoneSettingResponse> SetTimeZoneAsync(UpdateTimeZoneRequest request, CancellationToken cancellationToken = default)
    {
        var zone = string.IsNullOrWhiteSpace(request.TimeZone) ? null : request.TimeZone.Trim();
        var previous = string.IsNullOrWhiteSpace(request.Previous) ? null : request.Previous.Trim();
        if (zone is not null && HospitalClock.Zones().All(z => z.Id != zone))
            throw new ArgumentException("Choose a time zone from the list.");

        await using (var transaction = await dbContext.BeginLockedAsync([$"setting:{HospitalSetting.TimeZone}"], cancellationToken))
        {
            var setting = await dbContext.HospitalSettings.FindAsync([HospitalSetting.TimeZone], cancellationToken);
            if (setting?.Value != previous)
                throw new InvalidOperationException("Someone else changed the time zone in the meantime. Reload the page to see it.");
            if (setting?.Value != zone)
            {
                if (setting is null) dbContext.Add(setting = new HospitalSetting { Key = HospitalSetting.TimeZone });
                (setting.Value, setting.UpdatedAtUtc, setting.UpdatedByUserId) = (zone, config.Clock.UtcNow, currentUser.Id);
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        }

        await config.RefreshAsync();
        return await GetTimeZoneAsync(cancellationToken);
    }

    // ── Hospital details ─────────────────────────────────────────────────────

    /// <summary>
    /// Held alone while the profile changes, and shared while an invoice is issued or a payment recorded, so that
    /// no document gets a profile, and with it a currency, that is being replaced.
    /// </summary>
    public const string ProfileLock = "setting:HospitalProfile";

    public async Task<HospitalProfileResponse> GetProfileAsync(CancellationToken cancellationToken = default)
    {
        var saved = await dbContext.HospitalProfiles.AsNoTracking().Include(p => p.CreatedByUser)
            .OrderByDescending(p => p.Id).FirstOrDefaultAsync(cancellationToken);
        return new(HospitalIdentity.From(saved), saved?.DateFormat ?? HospitalClock.DateFormats[0], saved?.TimeFormat ?? HospitalClock.TimeFormats[0],
            await GetCurrencyChangeAsync(saved?.Currency, cancellationToken), saved?.CreatedAtUtc,
            saved?.CreatedByUser is { } by ? PersonName.Of(by) : null);
    }

    public async Task<HospitalProfileResponse> SetProfileAsync(UpdateHospitalProfileRequest request, CancellationToken cancellationToken = default)
    {
        var next = ReadProfile(request);
        var logoType = request.Logo is { Length: > 0 } logo ? LogoImage.Check(logo) : null;
        if (logoType is not null && request.RemoveLogo)
            throw new ArgumentException("Choose a new logo or remove the present one, not both.");

        string? uploaded = null;
        try
        {
            await using var transaction = await dbContext.BeginLockedAsync([ProfileLock], cancellationToken);
            var current = await dbContext.HospitalProfiles.AsNoTracking().OrderByDescending(p => p.Id).FirstOrDefaultAsync(cancellationToken);
            if ((current?.Id ?? 0) != request.Version)
                throw new InvalidOperationException("Someone else changed the hospital's details in the meantime. Reload the page to see them.");
            if (next.Currency != current?.Currency) await CheckCurrencyAsync(current?.Currency, request.ConfirmCurrency, cancellationToken);

            if (!request.RemoveLogo) (next.LogoFile, next.LogoContentType) = (current?.LogoFile, current?.LogoContentType);
            if (logoType is not null)
            {
                using var content = new MemoryStream(request.Logo!);
                uploaded = await files.UploadAsync(content, "logo" + LogoImage.Extension(logoType), logoType, cancellationToken);
                (next.LogoFile, next.LogoContentType) = (uploaded, logoType);
            }

            if (current is null || !SameContent(current, next))
            {
                (next.CreatedAtUtc, next.CreatedByUserId) = (config.Clock.UtcNow, currentUser.Id);
                dbContext.Add(next);
                await dbContext.SaveChangesAsync(cancellationToken);
                uploaded = null; // from here on the profile may be saved, and must not lose its file
                if (transaction is not null) await transaction.CommitAsync(cancellationToken);
            }
        }
        catch when (uploaded is not null)
        {
            await files.DeleteAsync(uploaded, CancellationToken.None); // no profile refers to it
            throw;
        }

        await config.RefreshAsync();
        return await GetProfileAsync(cancellationToken);
    }

    public async Task<(Stream Content, string ContentType)?> OpenLogoAsync(long version, CancellationToken cancellationToken = default)
    {
        var logo = await dbContext.HospitalProfiles.AsNoTracking().Where(p => p.Id == version && p.LogoFile != null)
            .Select(p => new { p.LogoFile, p.LogoContentType }).FirstOrDefaultAsync(cancellationToken);
        if (logo is not { LogoFile: { } file, LogoContentType: { } type }) return null;
        try { return (await files.DownloadAsync(file, cancellationToken), type); }
        catch (FileNotFoundException) { return null; }
    }

    private async Task CheckCurrencyAsync(string? current, bool confirmed, CancellationToken cancellationToken)
    {
        switch (await GetCurrencyChangeAsync(current, cancellationToken))
        {
            case CurrencyChange.Locked:
                throw new InvalidOperationException(
                    $"The currency can no longer be changed: invoices, payments or purchase orders were already made in {current}, and amounts are never converted.");
            case CurrencyChange.NeedsConfirmation when !confirmed:
                throw new InvalidOperationException(
                    "There are prices, invoices or orders already. Confirm that their amounts are in the chosen currency; none of them is converted.");
        }
    }

    private async Task<string> GetCurrencyChangeAsync(string? current, CancellationToken cancellationToken)
    {
        if (current is not null)
        {
            var since = await dbContext.HospitalProfiles.Where(p => p.Currency != null).MinAsync(p => p.CreatedAtUtc, cancellationToken);
            if (await dbContext.Invoices.AnyAsync(i => i.Profile!.Currency != null, cancellationToken)
                || await dbContext.Payments.AnyAsync(p => p.Profile!.Currency != null, cancellationToken)
                || await dbContext.PurchaseOrders.AnyAsync(o => o.CreatedAtUtc >= since, cancellationToken))
                return CurrencyChange.Locked;
        }
        return await dbContext.Invoices.AnyAsync(cancellationToken) || await dbContext.PurchaseOrders.AnyAsync(cancellationToken)
            || await dbContext.ChargeItems.AnyAsync(cancellationToken) || await dbContext.InventoryItems.AnyAsync(cancellationToken)
            ? CurrencyChange.NeedsConfirmation : CurrencyChange.Free;
    }

    private static HospitalProfile ReadProfile(UpdateHospitalProfileRequest r)
    {
        var profile = new HospitalProfile
        {
            Name = Line(r.Name, 150, "hospital name") ?? throw new ArgumentException("Enter the hospital's name."),
            TradingName = Line(r.TradingName, 150, "trading name"),
            PhysicalAddress = Text(r.PhysicalAddress, 300, "physical address"),
            PostalAddress = Text(r.PostalAddress, 300, "postal address"),
            Phone = Line(r.Phone, 50, "telephone number"),
            Email = Line(r.Email, 200, "email address"),
            Website = Line(r.Website, 200, "website"),
            RegistrationNumber = Line(r.RegistrationNumber, 50, "registration number"),
            TaxNumber = Line(r.TaxNumber, 50, "tax number"),
            DocumentFooter = Text(r.DocumentFooter, 500, "document footer"),
            Currency = Line(r.Currency, 3, "currency"),
            DateFormat = r.DateFormat ?? HospitalClock.DateFormats[0],
            TimeFormat = r.TimeFormat ?? HospitalClock.TimeFormats[0]
        };
        if (profile.Phone is { } phone && (!phone.Any(char.IsAsciiDigit) || phone.Any(c => !char.IsAsciiDigit(c) && !"+()-/., extEXT".Contains(c))))
            throw new ArgumentException("Enter a telephone number, for example +263 24 270 0000.");
        if (profile.Email is { } email && !(MailAddress.TryCreate(email, out var address) && address.Address == email && address.Host.Contains('.')))
            throw new ArgumentException("Enter an email address, for example info@hospital.example.");
        if (profile.Website is { } site && !(Uri.TryCreate(site, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) && uri.UserInfo.Length == 0 && uri.Host.Contains('.')))
            throw new ArgumentException("Enter a website that starts with https:// or http://.");
        if (profile.Currency is { } currency && !HospitalCurrency.All.ContainsKey(currency))
            throw new ArgumentException("Choose a currency from the list.");
        if (!HospitalClock.DateFormats.Contains(profile.DateFormat)) throw new ArgumentException("Choose a date format from the list.");
        if (!HospitalClock.TimeFormats.Contains(profile.TimeFormat)) throw new ArgumentException("Choose a time format from the list.");
        return profile;
    }

    private static string? Line(string? value, int max, string name) =>
        Text(value, max, name) is not { } text ? null
        : text.Contains('\n') ? throw new ArgumentException($"The {name} must be on one line.") : text;

    private static string? Text(string? value, int max, string name)
    {
        var text = value?.ReplaceLineEndings("\n").Trim();
        if (string.IsNullOrEmpty(text)) return null;
        if (text.Length > max) throw new ArgumentException($"The {name} can be at most {max} characters long.");
        if (text.Any(c => char.IsControl(c) && c != '\n')) throw new ArgumentException($"The {name} contains characters that cannot be printed.");
        return text;
    }

    private static bool SameContent(HospitalProfile a, HospitalProfile b) =>
        HospitalIdentity.From(a) with { Version = 0 } == HospitalIdentity.From(b) with { Version = 0 }
        && (a.DateFormat, a.TimeFormat, a.LogoFile) == (b.DateFormat, b.TimeFormat, b.LogoFile);

    // ── Appointments ─────────────────────────────────────────────────────────

    private sealed record Rule(string Key, string Name, int Min, int Max, string Unit, Func<AppointmentPolicy, int> Get, Func<AppointmentPolicy, int, AppointmentPolicy> With);

    /// <summary>The longest default is what patients may book at most.</summary>
    private static readonly Rule[] Rules =
    [
        new(HospitalSetting.AppointmentMinutes, "usual length of an appointment", SchedulingPolicy.Portal.MinMinutes, SchedulingPolicy.Portal.MaxMinutes, "minutes", p => p.DurationMinutes, (p, v) => p with { DurationMinutes = v }),
        new(HospitalSetting.BookingHorizonDays, "booking horizon", 1, 730, "days", p => p.BookingHorizonDays, (p, v) => p with { BookingHorizonDays = v }),
        new(HospitalSetting.CancellationNoticeHours, "notice for cancelling", 0, 720, "hours", p => p.CancellationNoticeHours, (p, v) => p with { CancellationNoticeHours = v }),
        new(HospitalSetting.RescheduleNoticeHours, "notice for rescheduling", 0, 720, "hours", p => p.RescheduleNoticeHours, (p, v) => p with { RescheduleNoticeHours = v }),
        new(HospitalSetting.SlotMinutes, "usual length of a slot", 5, 240, "minutes", p => p.SlotMinutes, (p, v) => p with { SlotMinutes = v })
    ];

    /// <summary>A value that is missing or cannot be right counts as not set.</summary>
    public static AppointmentPolicy ReadPolicy(IReadOnlyDictionary<string, string?> settings, AppointmentPolicy defaults) =>
        Rules.Aggregate(defaults, (policy, rule) =>
            int.TryParse(settings.GetValueOrDefault(rule.Key), NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            && value >= rule.Min && value <= rule.Max ? rule.With(policy, value) : policy);

    private AppointmentPolicy PolicyDefault => AppointmentPolicy.Default with { SlotMinutes = scheduling.DefaultSlotMinutes };

    public async Task<AppointmentPolicy> GetAppointmentPolicyAsync(CancellationToken cancellationToken = default) => ReadPolicy(
        await dbContext.HospitalSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken), PolicyDefault);

    /// <summary>Counts from the next booking or change on. Appointments that exist stay as they are.</summary>
    public async Task<AppointmentPolicy> SetAppointmentPolicyAsync(UpdateAppointmentPolicyRequest request, CancellationToken cancellationToken = default)
    {
        foreach (var rule in Rules)
            if (rule.Get(request.Policy) < rule.Min || rule.Get(request.Policy) > rule.Max)
                throw new ArgumentException($"The {rule.Name} must be between {rule.Min} and {rule.Max} {rule.Unit}.");

        await using (var transaction = await dbContext.BeginLockedAsync(["setting:Appointments"], cancellationToken))
        {
            var rows = await dbContext.HospitalSettings.ToDictionaryAsync(s => s.Key, cancellationToken);
            var current = ReadPolicy(rows.ToDictionary(r => r.Key, r => r.Value.Value), PolicyDefault);
            if (current != request.Previous)
                throw new InvalidOperationException("Someone else changed the appointment rules in the meantime. Reload the page to see them.");
            foreach (var rule in Rules.Where(r => r.Get(current) != r.Get(request.Policy)))
            {
                if (!rows.TryGetValue(rule.Key, out var row)) dbContext.Add(row = new HospitalSetting { Key = rule.Key });
                (row.Value, row.UpdatedAtUtc, row.UpdatedByUserId) =
                    (rule.Get(request.Policy).ToString(CultureInfo.InvariantCulture), config.Clock.UtcNow, currentUser.Id);
            }
            await dbContext.SaveChangesAsync(cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        }

        await config.RefreshAsync();
        return await GetAppointmentPolicyAsync(cancellationToken);
    }

    // ── Patient numbers ──────────────────────────────────────────────────────

    public async Task<PatientNumberSetting> GetPatientNumberAsync(CancellationToken cancellationToken = default) =>
        new(await dbContext.GetPatientNumberPrefixAsync(cancellationToken));

    /// <summary>Counts from the next new patient on. Patients keep the numbers they have.</summary>
    public async Task<PatientNumberSetting> SetPatientNumberAsync(UpdatePatientNumberRequest request, CancellationToken cancellationToken = default)
    {
        var prefix = request.Prefix?.Trim().ToUpperInvariant() ?? "";
        if (prefix.Length is 0 or > PatientNumbers.MaxPrefixLength || !char.IsAsciiLetter(prefix[0])
            || prefix.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '/')))
            throw new ArgumentException(
                $"The prefix must start with a letter and can have up to {PatientNumbers.MaxPrefixLength} letters, digits, hyphens and slashes, for example MRN-.");

        await using var transaction = await dbContext.BeginLockedAsync([$"setting:{HospitalSetting.PatientNumberPrefix}"], cancellationToken);
        var current = await dbContext.GetPatientNumberPrefixAsync(cancellationToken);
        if (current != request.Previous)
            throw new InvalidOperationException("Someone else changed the prefix for patient numbers in the meantime. Reload the page to see it.");
        if (prefix != current)
        {
            var row = await dbContext.HospitalSettings.FindAsync([HospitalSetting.PatientNumberPrefix], cancellationToken);
            if (row is null) dbContext.Add(row = new HospitalSetting { Key = HospitalSetting.PatientNumberPrefix });
            (row.Value, row.UpdatedAtUtc, row.UpdatedByUserId) = (prefix, config.Clock.UtcNow, currentUser.Id);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return new(prefix);
    }

    // ── Money ────────────────────────────────────────────────────────────────

    public Task<FinancePolicy> GetFinancePolicyAsync(CancellationToken cancellationToken = default) => FinanceRules.GetFinancePolicyAsync(dbContext, cancellationToken);

    /// <summary>Counts from the next payment, request or decision on. What was recorded stays as it is.</summary>
    public async Task<FinancePolicy> SetFinancePolicyAsync(UpdateFinancePolicyRequest request, CancellationToken cancellationToken = default)
    {
        var methods = (request.Policy.PaymentMethods ?? []).Select(m => Line(m, 30, "name of a payment method")).OfType<string>().ToList();
        if (methods.Count == 0) throw new ArgumentException("Keep at least one payment method.");
        if (methods.Distinct(StringComparer.OrdinalIgnoreCase).Count() != methods.Count) throw new ArgumentException("Each payment method can be given once.");
        // The built-in ones have a meaning, so they keep their spelling: "cash" would not be counted in the drawer.
        methods = [.. methods.Select(m => PaymentMethod.All.FirstOrDefault(b => string.Equals(b, m, StringComparison.OrdinalIgnoreCase)) ?? m)];
        if (string.Join('\n', methods).Length > 200) throw new ArgumentException("These are too many payment methods. Shorten their names or remove some.");
        if (!FinanceRules.AreDays(request.Policy.DebtDays ?? [])) throw new ArgumentException("Enter up to six numbers of days that go up, for example 30, 60, 90.");
        if (request.Policy.ManagerApprovalLimit is { } limit) FinanceRules.Cents(limit, "limit for accounts managers");
        var next = FinanceRules.ToSettings(request.Policy with { PaymentMethods = methods });

        await using (var transaction = await dbContext.BeginLockedAsync(["setting:Finance"], cancellationToken))
        {
            var current = FinanceRules.ToSettings(await GetFinancePolicyAsync(cancellationToken));
            var shown = FinanceRules.ToSettings(request.Previous);
            if (current.Any(c => c.Value != shown[c.Key]))
                throw new InvalidOperationException("Someone else changed the rules for money in the meantime. Reload the page to see them.");
            var rows = await dbContext.HospitalSettings.Where(s => s.Key.StartsWith("Finance.")).ToDictionaryAsync(s => s.Key, cancellationToken);
            foreach (var (key, value) in next.Where(n => n.Value != current[n.Key]))
            {
                if (!rows.TryGetValue(key, out var row)) dbContext.Add(row = new HospitalSetting { Key = key });
                (row.Value, row.UpdatedAtUtc, row.UpdatedByUserId) = (value, config.Clock.UtcNow, currentUser.Id);
            }
            await dbContext.SaveChangesAsync(cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        }
        return await GetFinancePolicyAsync(cancellationToken);
    }
}
