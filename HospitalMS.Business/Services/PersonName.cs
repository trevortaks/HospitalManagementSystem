using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Business.Services;

/// <summary>What to call an account's owner: the full name, or the username when no name was entered.</summary>
internal static class PersonName
{
    public static string Of(User user) => Of(user.FirstName, user.LastName, user.Username);

    public static string Of(string? firstName, string? lastName, string username) =>
        $"{firstName} {lastName}".Trim() is { Length: > 0 } fullName ? fullName : username;
}
