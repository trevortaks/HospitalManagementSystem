namespace HospitalMS.Web;

public static class ViewHelpers
{
    /// <summary>How long ago something was, for example "1 h 05 min".</summary>
    public static string Since(DateTime fromUtc, DateTime nowUtc)
    {
        var time = nowUtc > fromUtc ? nowUtc - fromUtc : TimeSpan.Zero;
        return time.TotalHours >= 1 ? $"{(int)time.TotalHours} h {time.Minutes:00} min" : $"{time.Minutes} min";
    }

    private static readonly string[] AvatarPalette =
        ["#07385c", "#1a77a6", "#17694a", "#7a5600", "#9a3d52", "#4c5a9e"];

    public static string AvatarColor(string name)
    {
        int h = 0;
        foreach (char c in name) h = c + ((h << 5) - h);
        return AvatarPalette[Math.Abs(h) % AvatarPalette.Length];
    }
}
