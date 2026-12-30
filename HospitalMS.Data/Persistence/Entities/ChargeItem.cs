namespace HospitalMS.Data.Persistence.Entities;

public sealed class ChargeItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Category { get; set; }
    public decimal UnitPrice { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>The list and code under which medical aids know this, see <see cref="Entities.TariffSection"/>. Null when they do not.</summary>
    public string? TariffSection { get; set; }
    public string? TariffCode { get; set; }
    /// <summary>The description in the tariff, which tells apart the lines of a code that is listed more than once.</summary>
    public string? TariffName { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
