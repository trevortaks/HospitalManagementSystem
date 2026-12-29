using System.Linq;
using System.Threading.RateLimiting;
using HospitalMS.API.Infrastructure;
using HospitalMS.Business;
using HospitalMS.Business.Services;
using HospitalMS.Business.Sms;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Extensions;
using HospitalMS.Common.RateLimiting;
using HospitalMS.Data.Extensions;
using HospitalMS.ServiceDefaults.Extensions;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.OpenApi;

if (args.Contains(DatabaseCheckCommand.Name)) return await DatabaseCheckCommand.RunAsync(args);
if (args.Contains(ResetSecondFactorCommand.Name)) return await ResetSecondFactorCommand.RunAsync(args);

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddControllers(options => options.Filters.Add<ConcurrentUpdateFilter>());
builder.Services.AddHospitalDataAccess(builder.Configuration);
builder.Services.AddHospitalSecurity(builder.Configuration, builder.Environment);
builder.Services.AddCurrentAccountCheck();
builder.Services.AddSingleton<AdminSetupGate>();
builder.Services.AddHospitalBusinessServices();
builder.Services.AddHostedService<AccountMailWorker>();
if (builder.Configuration.GetValue("Messages:Worker", true)) builder.Services.AddHostedService<MessageWorker>();

// The API only ever sees the web app's address, so sign-ins are limited per username here and
// per client address in HospitalMS.Web.
builder.Services.AddSingleton(_ => new SignInRateLimiter(
    builder.Configuration.GetValue(SignInRateLimiter.PerUsernameSetting, SignInRateLimiter.DefaultPerUsername)));

builder.Services.AddRateLimiter(opts =>
{
    opts.AddFixedWindowLimiter("register", limiter =>
    {
        limiter.PermitLimit = 10;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        limiter.QueueLimit = 0;
    });
    // Everyone shares this one; HospitalMS.Web also limits each address.
    opts.AddFixedWindowLimiter("sign-up", limiter =>
    {
        limiter.PermitLimit = 60;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
    // Forgotten passwords and links from emails. Emails are also limited per account, see AccountRecoveryService.
    opts.AddFixedWindowLimiter("recovery", limiter =>
    {
        limiter.PermitLimit = 60;
        limiter.Window = TimeSpan.FromMinutes(1);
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

    options.OperationFilter<BearerSecurityOperationFilter>();
});

var app = builder.Build();
_ = app.Services.GetRequiredService<AccountOptions>(); // a wrong setting stops the start, not the first visitor
_ = app.Services.GetRequiredService<SmsOptions>();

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
    app.UseExceptionHandler(errorApp =>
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
        }));
    app.UseHsts();
}

if (HasHttpsEndpoint(builder.Configuration))
{
    app.UseHttpsRedirection();
}

app.UseRouting();
app.UseRateLimiter();
app.UseHospitalSecurity();
app.UseHospitalConfig();
// Signed-in users only, unless an endpoint says [AllowAnonymous].
app.MapControllers().RequireAuthorization();
app.MapDefaultHealthChecks();

await app.Services.InitializeHospitalDatabaseAsync();
await app.Services.EnableOverlapConstraintIfConfiguredAsync(app.Configuration);

app.Run();
return 0;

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
