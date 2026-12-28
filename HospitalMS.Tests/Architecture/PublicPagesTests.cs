using System.Reflection;
using HospitalMS.Web.Controllers;
using HospitalMS.Web.Filters;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Tests.Architecture;

/// <summary>The site is open to the internet, so every page needs a session unless it is listed here.</summary>
public sealed class PublicPagesTests
{
    private static readonly string[] Public =
    [
        "AuthController.Code", // only after the password was right
        "AuthController.ForgotPassword", // always the same answer
        "AuthController.Login",
        "AuthController.Logout",
        "AuthController.Register", // the API allows it without an account only until the first Admin exists
        "AuthController.ResetPassword", // the secret of a link is the key
        "AuthController.SignUp", // creates a Patient account that sees nothing until staff link it
        "AuthController.VerifyEmail", // the secret of a link is the key
        "CalendarFeedController.Feed", // the secret in the address is the key
        "HomeController.Error",
        "HomeController.Index",
        "HomeController.Privacy"
    ];

    [Fact]
    public void OnlyListedPages_OpenWithoutSigningIn()
    {
        var open = typeof(HomeController).Assembly.GetTypes()
            .Where(type => type.IsAssignableTo(typeof(ControllerBase)) && !type.IsAbstract)
            .Where(type => type.GetCustomAttribute<RequireSessionAttribute>(inherit: true) is null)
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(method => !method.IsSpecialName && method.GetCustomAttribute<NonActionAttribute>() is null)
                .Where(method => method.GetCustomAttribute<RequireSessionAttribute>() is null)
                .Select(method => $"{type.Name}.{method.Name}"))
            .Distinct()
            .Order(StringComparer.Ordinal);

        Assert.Equal(Public, open);
    }
}
