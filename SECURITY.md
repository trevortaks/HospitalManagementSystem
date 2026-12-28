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

- `AuditInterceptor` turns every entity added, modified or deleted in `SaveChanges`/`SaveChangesAsync`
  into an `AuditEntries` row (entity type and id, Created/Updated/Deleted, the signed-in user, IP address,
  and the changed values as JSON). The rows are added to the same save, so they commit or roll back with
  the change they describe; the Audit page (`/audit`) and `/api/audit-entries` read them.
  `AuditEntry` itself and `INoAuditLog` types are not audited.
  Changes made through the web app show the web app's address, not the user's device, because the API
  only sees the web app's connection.
- Properties marked `[SensitiveData]` (and any property named `PasswordHash`, `Password`, `SecurityStamp`
  or `Secret`) are recorded as changed but with the value `***`. On `User` that covers `PasswordHash`
  and `CalendarFeedTokenHash`. Concurrency tokens are left out entirely.
- After a successful save each change also goes to `AuditLogger` (the application log), which records only
  the names of the changed properties, never their values, so patient data stays out of the log.
- The interceptor is registered in `AddHospitalDataAccess`:

```csharp
services.AddDbContext<HospitalDbContext>((serviceProvider, options) =>
{
    if (serviceProvider.GetService<AuditInterceptor>() is { } auditInterceptor)
        options.AddInterceptors(auditInterceptor);
});
```

## Form posts and simultaneous updates

- The web app refuses any POST without an antiforgery token, because the browser sends the session cookie
  by itself. The form tag helper adds the token; a `<form>` with a plain `action` attribute needs
  `@Html.AntiForgeryToken()`, and a script must send the form's token along.
- A refused form goes back to its page with a message (`ExpiredFormFilter`). Users see this when a page
  stays open across a deploy.
- `InventoryItem`, `Invoice` and `PurchaseOrder` have a concurrency token (PostgreSQL `xmin`). Stock
  movements, payments and goods receipts re-read and retry when another request got there first. Other
  saves of these records answer 409 instead of overwriting.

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
- The live site is behind Cloudflare. nginx takes the visitor's address from `CF-Connecting-IP`, but
  only on connections from the Cloudflare ranges listed in `deploy/deploy.sh`. If Cloudflare adds
  ranges (https://www.cloudflare.com/ips/), add them there; until then, visitors coming through them
  share one limit per Cloudflare address.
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
