namespace HospitalMS.Common.Auth;

public static class HospitalAuthSchemes
{
    /// <summary>
    /// The default scheme: forwards to JWT bearer for API calls and to the cookie scheme for pages.
    /// </summary>
    public const string Default = "HospitalMS";

    public const string CookieName = ".HospitalMS.Auth";
}
