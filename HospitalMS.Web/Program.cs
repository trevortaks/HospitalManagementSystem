using System;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Threading.RateLimiting;
using HospitalMS.Business;
using HospitalMS.Business.Services;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Extensions;
using HospitalMS.Data.Extensions;
using HospitalMS.Data.Persistence;
using HospitalMS.ServiceDefaults.Extensions;
using HospitalMS.Web.Infrastructure;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Fail fast rather than start with a signing key anyone who has read the repository knows.
JwtSecretGuard.EnsureSafe(
    builder.Configuration[$"{JwtSettings.SectionName}:Secret"],
    builder.Environment.IsDevelopment());

// One process serves the MVC pages and the REST API (/api/*); both call the same
// business services in-process.
builder.Services.AddControllersWithViews(options =>
{
    // CSRF protection for the cookie-authenticated pages; see ExemptApiControllersFromAntiforgery.
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Conventions.Add(new ExemptApiControllersFromAntiforgery());

    // REST endpoints: business-rule and constraint errors the action didn't catch become 4xx.
    options.Filters.Add<ApiBusinessExceptionFilter>();

    // Readable field names and binding messages for form validation.
    options.ModelMetadataDetailsProviders.Add(new HumanizedDisplayNames());
    var messages = options.ModelBindingMessageProvider;
    messages.SetValueMustNotBeNullAccessor(field => $"{field} is required.");
    messages.SetMissingBindRequiredValueAccessor(field => $"{field} is required.");
    messages.SetAttemptedValueIsInvalidAccessor((value, field) => $"'{value}' is not a valid value for {field}.");
    messages.SetValueIsInvalidAccessor(value => $"'{value}' is not a valid value.");
    messages.SetUnknownValueIsInvalidAccessor(field => $"{field} has an invalid value.");
    messages.SetValueMustBeANumberAccessor(field => $"{field} must be a number.");
});
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = ".HospitalMS.Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
});
builder.Services.AddHospitalDataAccess(builder.Configuration);

// Keys that protect the sign-in cookie, antiforgery tokens and TempData live in the database,
// so a restart doesn't sign everyone out and every instance can read the others' cookies.
// Optionally encrypt them at rest with a certificate (DataProtection:CertificatePath/Password).
var dataProtection = builder.Services.AddDataProtection()
    .SetApplicationName("HospitalMS")
    .PersistKeysToDbContext<HospitalDbContext>();
var keyCertificatePath = builder.Configuration["DataProtection:CertificatePath"];
if (!string.IsNullOrWhiteSpace(keyCertificatePath))
{
    dataProtection.ProtectKeysWithCertificate(X509CertificateLoader.LoadPkcs12FromFile(
        keyCertificatePath, builder.Configuration["DataProtection:CertificatePassword"]));
}

builder.Services.AddHospitalSecurity(builder.Configuration);
builder.Services.AddHospitalBusinessServices();

// A page the user's role may not use: show the same toast the API's 403 used to
// produce, on the page they came from, instead of a bare access-denied page.
builder.Services.Configure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme, options =>
{
    options.Events.OnRedirectToAccessDenied = context =>
    {
        var http = context.HttpContext;
        var tempData = http.RequestServices.GetRequiredService<ITempDataDictionaryFactory>().GetTempData(http);
        tempData["Error"] = "You don't have permission to do that.";
        tempData.Save();

        var referer = http.Request.Headers.Referer.ToString();
        var current = $"{http.Request.Scheme}://{http.Request.Host}{http.Request.PathBase}{http.Request.Path}{http.Request.QueryString}";
        var target = Uri.TryCreate(referer, UriKind.Absolute, out var refererUri)
                     && string.Equals(refererUri.Authority, http.Request.Host.Value, StringComparison.OrdinalIgnoreCase)
                     && !string.Equals(referer, current, StringComparison.OrdinalIgnoreCase)
            ? refererUri.PathAndQuery
            : "/dashboard";

        http.Response.Redirect(target);
        return Task.CompletedTask;
    };
});

// Sign-in and sign-up (page and API): 10 attempts a minute per client IP (AuthRateLimit:PermitLimit). Each client has
// its own window, so one client hammering the endpoint can't lock everyone else out. Behind
// a reverse proxy, configure forwarded headers so RemoteIpAddress is the real client.
var authPermitLimit = builder.Configuration.GetValue("AuthRateLimit:PermitLimit", 10);
builder.Services.AddRateLimiter(opts =>
{
    opts.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = authPermitLimit,
            Window = TimeSpan.FromMinutes(1),
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            QueueLimit = 0
        }));
    opts.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    opts.OnRejected = async (context, cancellationToken) =>
    {
        var http = context.HttpContext;
        var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait)
            ? (int)Math.Ceiling(wait.TotalSeconds)
            : 60;
        http.Response.Headers.RetryAfter = retryAfter.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var message = $"Too many attempts. Please wait {retryAfter} seconds and try again.";

        if (http.Request.Path.StartsWithSegments("/api"))
        {
            await http.Response.WriteAsJsonAsync(new { error = message }, cancellationToken);
            return;
        }

        // A page form: back to the same page with the message, instead of a bare 429.
        var tempData = http.RequestServices.GetRequiredService<ITempDataDictionaryFactory>().GetTempData(http);
        tempData["Error"] = message;
        tempData.Save();
        http.Response.StatusCode = StatusCodes.Status303SeeOther;
        http.Response.Headers.Location = $"{http.Request.PathBase}{http.Request.Path}";
    };
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "HospitalMS API",
        Version = "v1",
        Description = "Hospital Management System API."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Enter the JWT token returned by POST /api/auth/login."
    });

    // Document only the REST API, not the MVC pages, grouped as before (PatientsApi -> Patients).
    options.DocInclusionPredicate((_, api) =>
        api.RelativePath?.StartsWith("api/", StringComparison.OrdinalIgnoreCase) == true
        || api.RelativePath?.StartsWith("diagnostics", StringComparison.OrdinalIgnoreCase) == true);
    options.TagActionsBy(api =>
    [
        api.ActionDescriptor.RouteValues.TryGetValue("controller", out var controller) && controller is not null
            ? (controller.EndsWith("Api", StringComparison.Ordinal) ? controller[..^3] : controller)
            : "Default"
    ]);

    options.OperationFilter<BearerSecurityOperationFilter>();
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "HospitalMS API v1");
        options.RoutePrefix = "swagger";
    });
}
else
{
    // API callers get a problem+json body; pages get the friendly error page.
    app.UseWhen(
        context => context.Request.Path.StartsWithSegments("/api"),
        api => api.UseExceptionHandler(errorApp =>
            errorApp.Run(async context =>
            {
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                context.Response.ContentType = "application/problem+json";
                await context.Response.WriteAsJsonAsync(new
                {
                    type = "https://tools.ietf.org/html/rfc9110#section-15.6.1",
                    title = "An unexpected error occurred.",
                    status = 500
                });
            })));
    app.UseWhen(
        context => !context.Request.Path.StartsWithSegments("/api"),
        pages => pages.UseExceptionHandler("/Home/Error"));
    app.UseHsts();
}

if (HasHttpsEndpoint(builder.Configuration))
{
    app.UseHttpsRedirection();
}

app.UseRouting();
app.UseRateLimiter();
app.UseHospitalSecurity();
app.MapStaticAssets();
app.MapControllers();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapDefaultHealthChecks();

await app.Services.InitializeHospitalDatabaseAsync();
await EnsureBootstrapAdminAsync(app);

app.Run();

// Sign-up only creates Patient accounts, so the first Admin comes from configuration
// (BootstrapAdmin:Username/Email/Password). It is created once, while no Admin exists.
static async Task EnsureBootstrapAdminAsync(WebApplication app)
{
    var section = app.Configuration.GetSection("BootstrapAdmin");
    var username = section["Username"];
    var password = section["Password"];
    if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
    {
        return;
    }

    await using var scope = app.Services.CreateAsyncScope();
    var users = scope.ServiceProvider.GetRequiredService<IUserService>();
    var created = await users.EnsureAdminExistsAsync(
        username, section["Email"] ?? $"{username}@localhost", password);
    if (created)
    {
        app.Logger.LogWarning(
            "Created bootstrap Admin account '{Username}'. Create named Admin accounts, then " +
            "deactivate this one and remove the BootstrapAdmin settings.", username);
    }
}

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
