# Security Infrastructure

## JWT configuration

Configure JWT settings in `appsettings.json` or environment-specific configuration under `JwtSettings`:

```json
"JwtSettings": {
  "Secret": "ChangeThisJwtSecretInProduction1234567890",
  "Issuer": "HospitalMS.API",
  "Audience": "HospitalMS.Clients",
  "ExpiryMinutes": 60
}
```

- Use a secret with at least 32 characters.
- Keep the secret in secure configuration providers for non-development environments.
- Register the infrastructure with `builder.Services.AddHospitalSecurity(builder.Configuration);`
- Enable the middleware pipeline with `app.UseHospitalSecurity();`

## RBAC usage

- Roles are defined in `HospitalMS.Common/Constants/UserRoles.cs`.
- Permissions are defined and mapped in `HospitalMS.Common/Constants/Permissions.cs`.
- Decorate controllers or actions with `[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]`.
- Permission claims are emitted into JWT tokens automatically from the assigned roles.
- Authorization policies are registered for each permission and role.

## Audit logging integration

- `AuditLogger` captures user ID, IP address, request context, and custom details.
- `AuditInterceptor` inspects EF Core tracked entity changes during `SaveChanges` and `SaveChangesAsync`.
- Integrate the interceptor on a DbContext registration with:

```csharp
builder.Services.AddDbContext<HospitalDbContext>((serviceProvider, options) =>
{
    options.AddInterceptors(serviceProvider.GetRequiredService<AuditInterceptor>());
});
```

## Security middleware

- `SecurityHeadersMiddleware` adds HSTS, `X-Frame-Options`, `X-Content-Type-Options`, CSP, `Permissions-Policy`, and referrer policy headers.
- The web CSP blocks inline `<script>`, `<style>` and `on*` attributes. Put page scripts in `HospitalMS.Web/wwwroot/js/pages`
  and pass values through `data-` attributes; `ContentSecurityPolicyTests` checks the views. Inline `style` attributes are allowed.
- CORS origins are configured under `Security:AllowedOrigins`.
- Set production origins explicitly instead of allowing broad origin lists.

## Sign-in rate limiting

Attempts are counted per minute, successful or not. Over a limit, the login page answers 429 with
"Too many sign-in attempts. Try again in a minute."

| Limit | Where | Default | Setting |
| --- | --- | --- | --- |
| Per username (trimmed, case-insensitive) | `HospitalMS.API` | 10 | `RateLimiting:SignInsPerMinutePerUsername` |
| Per client address | `HospitalMS.Web` | 100 | `RateLimiting:SignInsPerMinutePerAddress` |

- The address limit is higher because everyone in a hospital can share one public address. Raise it
  if a shift change can exceed it.
- The web app takes the client address from `X-Forwarded-For` only when the connection comes from
  `ForwardedHeaders:TrustedProxy` (an IP address, or `gateway` for a proxy on the Docker host).
  Without that setting the header is ignored.
- The API has no address limit of its own, so do not publish it directly to the internet.

## Calendar feeds

- A doctor can create a private link (`/calendar-feeds/<token>.ics`) that shows their appointments without signing in.
- Only a SHA-256 hash of the token is stored. Replacing the link, turning it off, or deactivating the account stops it at once.
- Entries hold the appointment type, times and patient initials only; see `AppointmentCalendar`. Do not add names, MRNs, reasons or notes.

## Best practices

- Rotate JWT secrets regularly.
- Keep token lifetimes short and renew them through authenticated refresh flows.
- Always hash passwords with `PasswordHasher`; never store plaintext passwords.
- Apply the least-privilege role required for each user account.
- Review audit logs for sensitive operations such as billing, HR, and admin actions.
