using System;
using System.Linq;
using System.Threading.RateLimiting;
using HospitalMS.Business;
using HospitalMS.Common.Extensions;
using HospitalMS.Data.Extensions;
using HospitalMS.ServiceDefaults.Extensions;
using HospitalMS.Web.Infrastructure;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// One process serves the MVC pages and the REST API (/api/*); both call the same
// business services in-process.
builder.Services.AddControllersWithViews(options =>
{
    // CSRF protection for the cookie-authenticated pages; see ExemptApiControllersFromAntiforgery.
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Conventions.Add(new ExemptApiControllersFromAntiforgery());
});
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = ".HospitalMS.Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
});
builder.Services.AddHospitalDataAccess(builder.Configuration);
builder.Services.AddHospitalSecurity(builder.Configuration);
builder.Services.AddHospitalBusinessServices();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(60);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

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

builder.Services.AddRateLimiter(opts =>
{
    opts.AddFixedWindowLimiter("auth", limiter =>
    {
        limiter.PermitLimit = 10;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        limiter.QueueLimit = 0;
    });
    opts.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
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
app.UseSession();
app.UseHospitalSecurity();
app.MapStaticAssets();
app.MapControllers();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapDefaultHealthChecks();

await app.Services.InitializeHospitalDatabaseAsync();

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
