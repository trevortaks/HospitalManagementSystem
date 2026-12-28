using System.Diagnostics;
using HospitalMS.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace HospitalMS.Web.Controllers;

public class HomeController : Controller
{
    /// <summary>Visitors get the public home page; signed-in users go straight to their dashboard.</summary>
    public IActionResult Index()
        => string.IsNullOrEmpty(HttpContext.Session.GetString("jwt_token"))
            ? View()
            : RedirectToAction("Index", "Dashboard");

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
        => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
