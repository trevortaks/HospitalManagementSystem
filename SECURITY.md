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

## Cookies, keys and scale-out

- Pages keep no server-side session. The layout and views read the user's name and role from the
  sign-in cookie's claims, so any instance can serve any request and a restart loses nothing.
- The sign-in cookie, antiforgery tokens and TempData are protected with ASP.NET Core Data
  Protection keys stored in the database (`DataProtectionKeys` table, application name
  `HospitalMS`). All instances pointed at the same database share them, and keys survive restarts.
- The keys are stored unencrypted unless you set `DataProtection:CertificatePath` (a PFX file) and
  `DataProtection:CertificatePassword`; then they are encrypted with that certificate. Anyone who
  can read the `DataProtectionKeys` table could otherwise forge sign-in cookies, so restrict
  database access, or configure the certificate.
- Key rows are excluded from the audit log.
- With no connection string (in-memory database) keys live only as long as the process.

## Sign-in protection

- **Rate limit:** sign-in and sign-up (`/auth/login`, `/auth/register`, `/api/auth/*`) allow 10
  attempts per minute **per client IP** (`AuthRateLimit:PermitLimit`). Pages are sent back to the
  form with a "Too many attempts" message; the API answers 429 with `Retry-After`. Behind a reverse
  proxy, configure forwarded headers, or every client shares the proxy's IP.
- **Account lockout:** after 5 failed sign-ins in a row an account is locked for 15 minutes
  (`LoginLockout:MaxFailedAttempts`, `LoginLockout:LockoutMinutes`). While locked even the right
  password is refused. A successful sign-in resets the count. An Admin can clear a lockout with
  `POST /api/users/{id}/unlock`; `GET /api/users` shows `lockedUntilUtc`.
- Trade-off: anyone who knows a username can lock that account for 15 minutes by guessing wrong.
  The per-IP rate limit slows that down; raise `MaxFailedAttempts` if it becomes a nuisance.
- Unknown usernames take as long to refuse as wrong passwords, so timing doesn't reveal which
  usernames exist.

## Patient records

Patients are never deleted. "Archive" (Admin only; `DELETE /api/patients/{id}` also archives)
hides a patient from lists, pickers and dashboard counts and records who archived them and when.
Their encounters, prescriptions, invoices and audit history are untouched. Archived patients can't
be edited; an Admin can list them (`/patients?archived=true`, `GET /api/patients?archived=true`)
and restore them.

## Concurrent updates

Inventory items, invoices, purchase orders and users carry a concurrency token (PostgreSQL `xmin`).
Stock movements, payments and goods receipts re-read and retry when another request changed
the same row first, so concurrent requests can't oversell stock or lose a payment. After
repeated conflicts the request fails with "changed by someone else" instead of overwriting.
A conflicting save anywhere else is refused the same way (409 from the API) rather than a 500.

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

- `AuditInterceptor` turns every entity added, modified or deleted in `SaveChanges`/`SaveChangesAsync`
  into an `AuditEntries` row (entity type and id, Created/Updated/Deleted, the signed-in user, IP address,
  and the changed values as JSON). The rows are added to the same save, so they commit or roll back with
  the change they describe; the Audit page (`/audit`) and `/api/audit-entries` read them.
  `AuditEntry` itself, `INoAuditLog` types and Data Protection key rows are not audited.
- Properties marked `[SensitiveData]` (and any property named `PasswordHash`, `Password`, `SecurityStamp`
  or `Secret`) are recorded as changed but with the value `***`. On `User` that covers `PasswordHash`,
  `FailedLoginCount`, `LockoutEndUtc` and `Version`. Concurrency tokens are left out entirely.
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
