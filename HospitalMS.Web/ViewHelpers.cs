namespace HospitalMS.Web;

public static class ViewHelpers
{
    private static readonly string[] AvatarPalette =
        ["#07385c", "#1a77a6", "#17694a", "#7a5600", "#9a3d52", "#4c5a9e"];

    public static string AvatarColor(string name)
    {
        int h = 0;
        foreach (char c in name) h = c + ((h << 5) - h);
        return AvatarPalette[Math.Abs(h) % AvatarPalette.Length];
    }
}
