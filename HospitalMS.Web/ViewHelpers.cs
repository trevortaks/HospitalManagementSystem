namespace HospitalMS.Web;

public static class ViewHelpers
{
    // Avatar backgrounds are CSS classes (.avatar-bg-0 … .avatar-bg-5 in dashboard.css) rather
    // than inline styles, because the Content-Security-Policy forbids style="" attributes.
    private const int AvatarPaletteSize = 6;

    /// <summary>Stable avatar colour class for a name: "avatar-bg-0" … "avatar-bg-5".</summary>
    public static string AvatarClass(string name)
    {
        int h = 0;
        foreach (char c in name) h = c + ((h << 5) - h);
        return $"avatar-bg-{Math.Abs(h % AvatarPaletteSize)}";
    }

    /// <summary>Width class for a percentage, clamped to 0–100: "pct-w-0" … "pct-w-100".</summary>
    public static string WidthPctClass(double percent) => $"pct-w-{Clamp(percent, 100)}";

    /// <summary>Height class for a bar chart bar in pixels, clamped to 0–120: "bar-h-0" … "bar-h-120".</summary>
    public static string BarHeightClass(double pixels) => $"bar-h-{Clamp(pixels, 120)}";

    private static int Clamp(double value, int max) =>
        double.IsNaN(value) ? 0 : (int)Math.Round(Math.Clamp(value, 0, max), MidpointRounding.AwayFromZero);
}
