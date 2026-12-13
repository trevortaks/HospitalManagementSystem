using System.ComponentModel.DataAnnotations;
using HospitalMS.Common.Audit;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Middleware;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace HospitalMS.Common.Extensions;

public static class SecurityExtensions
{
    public static IServiceCollection AddHospitalSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddSecurityHeaders(configuration);

        services
            .AddOptions<JwtSettings>()
            .Bind(configuration.GetSection(JwtSettings.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                static settings => !string.IsNullOrWhiteSpace(settings.Secret) && settings.Secret.Length >= 32,
                "JWT secret must be at least 32 characters long.")
            .ValidateOnStart();

        services
            .AddOptions<LoginLockoutSettings>()
            .Bind(configuration.GetSection(LoginLockoutSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IJwtTokenProvider, JwtTokenProvider>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddScoped<IAuditLogger, AuditLogger>();
        services.AddScoped<AuditInterceptor>();

        var jwtSettings = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();
        Validator.ValidateObject(jwtSettings, new ValidationContext(jwtSettings), validateAllProperties: true);

        // One host serves two kinds of client: API callers that send a bearer token, and
        // browser pages that sign in once and carry a cookie. The policy scheme below picks
        // the right handler per request, so [Authorize]/[RoleBasedAuth] work the same for both.
        services
            .AddAuthentication(options =>
            {
                options.DefaultScheme = HospitalAuthSchemes.Default;
                options.DefaultChallengeScheme = HospitalAuthSchemes.Default;
            })
            .AddPolicyScheme(HospitalAuthSchemes.Default, "Bearer token or sign-in cookie", options =>
            {
                options.ForwardDefaultSelector = static context =>
                {
                    var authorization = context.Request.Headers.Authorization.ToString();
                    if (authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                        || context.Request.Path.StartsWithSegments("/api"))
                    {
                        return JwtBearerDefaults.AuthenticationScheme;
                    }

                    return CookieAuthenticationDefaults.AuthenticationScheme;
                };
            })
            .AddJwtBearer(options =>
            {
                options.RequireHttpsMetadata = false;
                options.SaveToken = true;
                options.TokenValidationParameters = JwtTokenProvider.CreateValidationParameters(jwtSettings);
            })
            .AddCookie(options =>
            {
                options.Cookie.Name = HospitalAuthSchemes.CookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.LoginPath = "/auth/login";
                options.LogoutPath = "/auth/logout";
                options.ExpireTimeSpan = TimeSpan.FromMinutes(jwtSettings.ExpiryMinutes);
                options.SlidingExpiration = true;
            });

        services.AddAuthorization(options =>
        {
            foreach (var permission in Permissions.All)
            {
                options.AddPolicy(permission, policy => policy.RequireClaim(Permissions.PermissionClaimType, permission));
            }

            foreach (var role in UserRoles.All)
            {
                options.AddPolicy($"{UserRoles.PolicyPrefix}{role}", policy => policy.RequireRole(role));
            }
        });

        return services;
    }

    public static IApplicationBuilder UseHospitalSecurity(this IApplicationBuilder app)
    {
        app.UseSecurityHeaders();
        app.UseAuthentication();
        app.UseAuthorization();
        return app;
    }
}
