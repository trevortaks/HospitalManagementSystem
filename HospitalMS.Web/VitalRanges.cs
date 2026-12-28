using System.Globalization;
using System.Text.Json;

namespace HospitalMS.Web;

/// <summary>Inclusive normal range for one vital sign.</summary>
public sealed record VitalRange(decimal Low, decimal High)
{
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Low}\u2013{High}");
}

/// <summary>
/// Resting normal ranges by patient age, used to highlight abnormal vitals when viewing and
/// capturing them. This is the only place the limits are defined: the vitals dialogs receive them
/// through <see cref="ToJson"/>. Children's heart rate, respiratory rate and blood pressure follow
/// the PALS (Pediatric Advanced Life Support) tables. Height and weight are never flagged.
/// </summary>
public sealed record VitalRanges(
    VitalRange HeartRate,
    VitalRange RespiratoryRate,
    VitalRange Systolic,
    VitalRange Diastolic)
{
    public VitalRange Temperature { get; } = new(36.0m, 37.5m);
    public VitalRange OxygenSaturation { get; } = new(95, 100);

    private static readonly VitalRanges Newborn    = new(new(100, 205), new(30, 60), new(67, 84),   new(35, 53));
    private static readonly VitalRanges Infant     = new(new(100, 180), new(30, 53), new(72, 104),  new(37, 56));
    private static readonly VitalRanges Toddler    = new(new(98, 140),  new(22, 37), new(86, 106),  new(42, 63));
    private static readonly VitalRanges Preschool  = new(new(80, 120),  new(20, 28), new(89, 112),  new(46, 72));
    private static readonly VitalRanges SchoolAge  = new(new(75, 118),  new(18, 25), new(97, 115),  new(57, 76));
    private static readonly VitalRanges Preteen    = new(new(75, 118),  new(18, 25), new(102, 120), new(61, 80));
    private static readonly VitalRanges Adolescent = new(new(60, 100),  new(12, 20), new(110, 131), new(64, 83));
    private static readonly VitalRanges Adult      = new(new(60, 100),  new(12, 20), new(90, 139),  new(60, 89));

    /// <summary>Ranges for the patient's age on <paramref name="on"/>; adult when the birth date is unknown.</summary>
    public static VitalRanges For(DateTime? dateOfBirth, DateTime on)
    {
        if (dateOfBirth is not { } dob) return Adult;
        bool Under(int years) => on.Date < dob.Date.AddYears(years);

        return on.Date < dob.Date.AddMonths(1) ? Newborn
            : Under(1)  ? Infant
            : Under(3)  ? Toddler
            : Under(6)  ? Preschool
            : Under(10) ? SchoolAge
            : Under(12) ? Preteen
            : Under(18) ? Adolescent
            : Adult;
    }

    /// <summary>"↑" above the range, "↓" below it, empty when normal or not recorded.</summary>
    public static string Flag(decimal? value, VitalRange range) =>
        value > range.High ? "↑" : value < range.Low ? "↓" : "";

    /// <summary>The ranges as {"input name": [low, high]} for js/pages/vitals-modal.js.</summary>
    public string ToJson() => JsonSerializer.Serialize(new Dictionary<string, decimal[]>
    {
        ["TemperatureCelsius"]     = [Temperature.Low, Temperature.High],
        ["HeartRateBpm"]           = [HeartRate.Low, HeartRate.High],
        ["RespiratoryRate"]        = [RespiratoryRate.Low, RespiratoryRate.High],
        ["BloodPressureSystolic"]  = [Systolic.Low, Systolic.High],
        ["BloodPressureDiastolic"] = [Diastolic.Low, Diastolic.High],
        ["OxygenSaturationPct"]    = [OxygenSaturation.Low, OxygenSaturation.High]
    });
}
