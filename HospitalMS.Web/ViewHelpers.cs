using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Web;

public static class ViewHelpers
{
    /// <summary>The address of this page with some of its query changed, so that a link keeps the search and the order.</summary>
    public static string UrlWith(HttpRequest request, params (string Key, string? Value)[] changes)
    {
        var query = request.Query
            .Where(q => !changes.Any(c => string.Equals(c.Key, q.Key, StringComparison.OrdinalIgnoreCase)))
            .SelectMany(q => q.Value, (q, value) => KeyValuePair.Create(q.Key, value))
            .Concat(changes.Select(c => KeyValuePair.Create(c.Key, c.Value)))
            .Where(q => !string.IsNullOrEmpty(q.Value));
        return $"{request.PathBase}{request.Path}{QueryString.Create(query)}";
    }

    /// <summary>"PartiallyPaid" as "Partially paid".</summary>
    public static string Words(string value) =>
        string.Concat(value.Select((c, i) => i > 0 && char.IsUpper(c) ? $" {char.ToLowerInvariant(c)}" : c.ToString()));

    /// <summary>A payment method. Those that the hospital added are shown as they were entered.</summary>
    public static string Method(string method) => Data.Persistence.Entities.PaymentMethod.All.Contains(method) ? Words(method) : method;

    /// <summary>How long ago something was, for example "1 h 05 min".</summary>
    public static string Since(DateTime fromUtc, DateTime nowUtc)
    {
        var time = nowUtc > fromUtc ? nowUtc - fromUtc : TimeSpan.Zero;
        return time.TotalHours >= 1 ? $"{(int)time.TotalHours} h {time.Minutes:00} min" : $"{time.Minutes} min";
    }

    /// <summary>A laboratory flag in full, for readers who do not know "LL".</summary>
    public static string LabFlag(string flag) => flag switch
    {
        LabResultFlag.High => "High",
        LabResultFlag.Low => "Low",
        LabResultFlag.CriticalHigh => "Critically high",
        LabResultFlag.CriticalLow => "Critically low",
        _ => flag
    };

    private static readonly string[] AvatarPalette =
        ["#07385c", "#1a77a6", "#17694a", "#7a5600", "#9a3d52", "#4c5a9e"];

    public static string AvatarColor(string name)
    {
        int h = 0;
        foreach (char c in name) h = c + ((h << 5) - h);
        return AvatarPalette[Math.Abs(h) % AvatarPalette.Length];
    }
}
