# Security Infrastructure

## JWT configuration

JWT settings live under `JwtSettings`. `appsettings.json` deliberately has no secret; only
`appsettings.Development.json` carries a development value:

```json
"JwtSettings": {
  "Secret": "<at least 32 random characters>",
  "Issuer": "HospitalMS.Web",
  "Audience": "HospitalMS.Clients",
  "ExpiryMinutes": 60
}
```

- Outside Development the app refuses to start if the secret is missing or is one of the sample
  values published in this repository (`HospitalMS.Common/Auth/JwtSecretGuard.cs`). Set
  `JwtSettings__Secret` from a secret store, e.g. a value from `openssl rand -base64 48`.
- Use a secret with at least 32 characters.
- Register the infrastructure with `builder.Services.AddHospitalSecurity(builder.Configuration);`
- Enable the middleware pipeline with `app.UseHospitalSecurity();`

## Accounts

- Anonymous sign-up (`/auth/register`, `POST /api/auth/register`) only creates **Patient** accounts.
  Any other role needs a signed-in Admin: the register page shows a role picker to Admins, and
  the API accepts a non-Patient role only with an Admin's bearer token (otherwise 403).
- Passwords must be 8–72 characters with at least one letter and one digit (`PasswordPolicy`).
- The first Admin comes from configuration: `BootstrapAdmin:Username`, `:Email` and `:Password`
  (`BOOTSTRAP_ADMIN_*` in `.env` for Docker). It is created at startup only while no Admin
  exists. `appsettings.Development.json` sets `admin` / `Admin12345` for local use.

## Concurrent updates

Inventory items, invoices and purchase orders carry a concurrency token (PostgreSQL `xmin`).
Stock movements, payments and goods receipts re-read and retry when another request changed
the same row first, so concurrent requests can't oversell stock or lose a payment. After
repeated conflicts the request fails with "changed by someone else" instead of overwriting.

## RBAC usage

- Roles are defined in `HospitalMS.Common/Constants/UserRoles.cs`.
- Permissions are defined and mapped in `HospitalMS.Common/Constants/Permissions.cs`.
- Decorate controllers or actions with `[RoleBasedAuth(UserRoles.Admin, UserRoles.Doctor)]`.
- Permission claims are emitted into JWT tokens automatically from the assigned roles.
- Web pages sign in with a cookie (`.HospitalMS.Auth`) that carries the same claims as the JWT; the default `HospitalMS` policy scheme uses the JWT for `/api/*` (or any `Authorization: Bearer` request) and the cookie otherwise, so the API never accepts the page cookie.
- Page form posts (POST/PUT/PATCH/DELETE) must carry an antiforgery token: `AutoValidateAntiforgeryToken` is a global MVC filter, and the form tag helper or `@Html.AntiForgeryToken()` adds the token to forms. Controllers marked `[ApiController]` are exempt (see `HospitalMS.Web/Infrastructure/AntiforgeryConventions.cs`) because they authenticate with a bearer token, which browsers never send automatically.
- A page the signed-in role may not use redirects back with a "You don't have permission" toast; the API returns 401/403.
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
- CORS origins are configured under `Security:AllowedOrigins`.
- Set production origins explicitly instead of allowing broad origin lists.

## Best practices

- Rotate JWT secrets regularly.
- Keep token lifetimes short and renew them through authenticated refresh flows.
- Always hash passwords with `PasswordHasher`; never store plaintext passwords.
- Apply the least-privilege role required for each user account.
- Review audit logs for sensitive operations such as billing, HR, and admin actions.
