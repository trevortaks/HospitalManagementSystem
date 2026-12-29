using System;
using System.Linq;
using HospitalMS.Business;
using HospitalMS.Business.Services;
using HospitalMS.Common.Extensions;
using HospitalMS.Common.RateLimiting;
using HospitalMS.Data.Extensions;
using HospitalMS.ServiceDefaults.Extensions;
using HospitalMS.Web.Controllers;
using HospitalMS.Web.Filters;
using HospitalMS.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<ApiErrorFilter>();
    // The browser sends the session cookie by itself, so every form post must also carry a token
    // that only our own pages contain.
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add<ExpiredFormFilter>();
});
builder.Services.AddHospitalDataAccess(builder.Configuration);
builder.Services.AddHospitalSecurity(builder.Configuration, builder.Environment);
builder.Services.AddHospitalBusinessServices();
builder.AddSessionStore();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(60);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});
// Not Always: antiforgery then throws on plain http, which health checks and local containers use.
builder.Services.AddAntiforgery(options => options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest);
void UseApiAddress(HttpClient client) =>
    client.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"] ?? "http://localhost:5002");
builder.Services.AddHttpClient("HospitalAPI", UseApiAddress);
// Log lines include the address of the page being served, which for a calendar feed is a secret.
builder.Services.AddHttpClient(CalendarFeedController.FeedClient, UseApiAddress).RemoveAllLoggers();

builder.Services.AddSingleton(_ => new SignInRateLimiter(
    builder.Configuration.GetValue(SignInRateLimiter.PerAddressSetting, SignInRateLimiter.DefaultPerAddress)));
// Counted apart from sign-ins, and much lower: one address rarely needs several new accounts.
builder.Services.AddKeyedSingleton(SignInRateLimiter.SignUpKey, (_, _) => new SignInRateLimiter(
    builder.Configuration.GetValue(SignInRateLimiter.SignUpsPerAddressSetting, SignInRateLimiter.DefaultSignUpsPerAddress)));
// Forgotten passwords and links from emails.
builder.Services.AddKeyedSingleton(SignInRateLimiter.RecoveryKey, (_, _) => new SignInRateLimiter(
    builder.Configuration.GetValue(SignInRateLimiter.RecoveriesPerAddressSetting, SignInRateLimiter.DefaultRecoveriesPerAddress)));

var app = builder.Build();

// First, so that everything after it sees the real client address and scheme.
app.UseTrustedProxyHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

if (HasHttpsEndpoint(builder.Configuration))
{
    app.UseHttpsRedirection();
}

app.UseRouting();
app.UseHospitalSecurity();
app.UseHospitalConfig();
app.UseSession();
app.MapStaticAssets();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapDefaultHealthChecks();

if (app.Environment.IsDevelopment())
{
    await app.Services.InitializeHospitalDatabaseAsync();
}

app.Run();

static bool HasHttpsEndpoint(IConfiguration configuration)
{
    if (!string.IsNullOrWhiteSpace(configuration["ASPNETCORE_HTTPS_PORT"]) ||
        !string.IsNullOrWhiteSpace(configuration["HTTPS_PORT"]))
    {
        return true;
    }

    var urls = configuration["ASPNETCORE_URLS"] ?? configuration["urls"];

    return !string.IsNullOrWhiteSpace(urls) &&
           urls.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
               .Any(url => url.StartsWith("https://", StringComparison.OrdinalIgnoreCase));
}
