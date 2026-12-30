namespace HospitalMS.Data.Persistence.Entities;

public sealed class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InvoiceId { get; set; }
    public Guid RecordedByUserId { get; set; }
    public decimal Amount { get; set; }
    public string Method { get; set; } = PaymentMethod.Cash;

    /// <summary>What was handed over, when that was not the hospital's currency. <see cref="Amount"/> is always in the hospital's.</summary>
    public string? Currency { get; set; }
    public decimal? CurrencyAmount { get; set; }
    /// <summary>How much of <see cref="Currency"/> one unit of the hospital's currency was at that moment.</summary>
    public decimal? ExchangeRate { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? Notes { get; set; }

    /// <summary>The hospital's details on the receipt. Null when none were set up at that time.</summary>
    public long? ProfileId { get; set; }
    public DateTime PaidAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>The cashier's shift. Null for payments outside one.</summary>
    public Guid? ShiftId { get; set; }

    public CashierShift? Shift { get; set; }
    public ICollection<PaymentAdjustment> Adjustments { get; set; } = [];
    public HospitalProfile? Profile { get; set; }
    public Invoice Invoice { get; set; } = null!;
    public User RecordedByUser { get; set; } = null!;
}

public static class PaymentMethod
{
    public const string Cash         = "Cash";
    public const string Card         = "Card";
    public const string BankTransfer = "BankTransfer";
    public const string Insurance    = "Insurance";
    public const string MobileMoney  = "MobileMoney";
    public static readonly string[] All = [Cash, Card, BankTransfer, Insurance, MobileMoney];
}
