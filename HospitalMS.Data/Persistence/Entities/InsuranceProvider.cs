namespace HospitalMS.Data.Persistence.Entities;

public sealed class InsuranceProvider
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string? ContactPhone { get; set; }
    public string? ContactEmail { get; set; }
    public string? Address { get; set; }
    /// <summary>What this insurer pays, one for each period: the latest that had started on the day of treatment counts.</summary>
    public ICollection<InsuranceProviderTariff> Tariffs { get; set; } = [];
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>An insurer pays by this tariff from its first day until the next one of the insurer starts.</summary>
public sealed class InsuranceProviderTariff
{
    public Guid ProviderId { get; set; }
    public Guid TariffScheduleId { get; set; }
    public TariffSchedule TariffSchedule { get; set; } = null!;
}
