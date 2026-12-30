namespace HospitalMS.Data.Persistence.Entities;

/// <summary>
/// What one unit of the hospital's currency was worth on one day. Rows are only ever added: when a day has several, the last
/// one counts from then on, and payments keep the rate they were taken at.
/// </summary>
public sealed class ExchangeRate
{
    public long Id { get; set; }
    /// <summary>The hospital's currency at that time. A rate says nothing about another one.</summary>
    public required string BaseCurrency { get; set; }
    public required string Currency { get; set; }
    /// <summary>In the hospital's time zone.</summary>
    public DateOnly Day { get; set; }
    /// <summary>How much of <see cref="Currency"/> is one unit of <see cref="BaseCurrency"/>.</summary>
    public decimal Rate { get; set; }
    public DateTime SetAtUtc { get; set; }
    public Guid SetByUserId { get; set; }
    public User SetByUser { get; set; } = null!;
}
