# Hospital Management System

HospitalMS is a monolithic .NET application: a single ASP.NET Core host (`HospitalMS.Web`) serves both the MVC web front end and the REST API (`/api/*`), with an Aspire AppHost for local orchestration, shared service defaults, and a PostgreSQL dependency.

## Architecture

One deployable, layered internally by class library:

| Project | Role |
| --- | --- |
| `HospitalMS.Web` | The application host. MVC pages (`Controllers/`) and REST API controllers (`Controllers/Api/`) both call the business services in-process. |
| `HospitalMS.Business` | Domain services and request/response models. |
| `HospitalMS.Data` | EF Core `DbContext`, entities, migrations. |
| `HospitalMS.Common` | Auth (JWT + cookie), RBAC constants, audit, security headers. |
| `HospitalMS.ServiceDefaults` | OpenTelemetry, health checks, service discovery. |
| `HospitalMS.AppHost` | Aspire orchestration for local development (PostgreSQL + the app). |

Authentication uses one default scheme that picks per request: API calls (`/api/*` or an `Authorization: Bearer` header) are authenticated with the JWT from `POST /api/auth/login`; pages use a sign-in cookie issued at `/auth/login`. Both carry the same role and permission claims, so `[RoleBasedAuth]` rules apply identically to pages and API endpoints.

Sign-up only creates Patient accounts; staff accounts are created by an Admin. In Development a bootstrap Admin (`admin` / `Admin12345`) is created on first start — see [SECURITY.md](SECURITY.md#accounts).

## Database schema

EF Core migrations in `HospitalMS.Data/Persistence/Migrations` are the only source of the schema.
The app applies pending migrations at startup (`InitializeHospitalDatabaseAsync`). To change the
schema, edit the entities / `HospitalDbContext`, then add a migration:

```bash
dotnet ef migrations add <Name> --project HospitalMS.Data --startup-project HospitalMS.Data --output-dir Persistence/Migrations
```

`SchemaTests` fails if the model has changes that no migration contains. The first migration,
`ConsolidatedSchema`, is the baseline. A database created before it (by the old hand-written
SQL) is upgraded once at startup and marked as at the baseline; see `Persistence/LegacySchema.cs`,
which is frozen and must not be edited.

## Validation and errors

- **Forms:** page POSTs go through `AppController.RunAsync`, which refuses a form that failed model
  validation before calling a service. Non-nullable `string` fields of the request models are
  required; values of the wrong type (a bad date or number) are rejected. The form is shown again
  with the entered values and the field errors.
- **Database rules:** unique, foreign-key, not-null and length violations are translated in
  `HospitalDbContext.SaveChangesAsync` (`HospitalMS.Data/Persistence/DatabaseErrors.cs`) into
  business exceptions with a readable message, e.g. "A patient with this medical record number
  already exists." Pages show it as a form error or toast; the API returns 409 (duplicate, record
  in use) or 400 (invalid value) via `ApiBusinessExceptionFilter`, instead of a 500.

## Lists and paging

Long lists are paged in the database, never loaded whole.

- **Pages** (patients, appointments, encounters, prescriptions, lab orders, imaging, invoices,
  purchase orders, quality incidents, audit log) show 25 rows (audit: 50) with a pager; filters
  and the search box are kept in the page links. Patient search matches every word against name,
  MRN, email or phone; appointment search matches patient and doctor names. Both run on the
  server, across all pages.
- **API** list endpoints take `?page=` (from 1) and `?pageSize=` (default 50, max 200; out-of-range
  values are clamped, a page past the end returns the last page). `/api/patients` and
  `/api/appointments` also take `?q=` for search. The body is still a JSON array of one page;
  the totals are in response headers, exposed to allowed CORS origins:

  | Header | Meaning |
  | --- | --- |
  | `X-Total-Count` | rows matching the filters, across all pages |
  | `X-Page`, `X-Page-Size`, `X-Total-Pages` | where this page is |
  | `Link` | `first`, `prev`, `next`, `last` URLs (RFC 8288), with the other query values kept |

  `/api/audit-entries` still accepts its older `?limit=` as a page size.
- New list queries should order by a unique last key (the services use `Id`) and finish with
  `ToPagedResultAsync` (`HospitalMS.Business/Models/Paging.cs`) so pages don't overlap.

## Local development

### Aspire dashboard

Run the local stack with:

```bash
dotnet run --project HospitalMS.AppHost
```

Default local endpoints:

- Aspire dashboard: http://localhost:18888
- App (web pages + REST API under `/api`): http://localhost:5001
- Swagger UI (Development only): http://localhost:5001/swagger
- PostgreSQL: localhost:5432

The dashboard surfaces resource state, health checks, environment variables, logs, traces, and metrics for all locally orchestrated services.

For dashboard navigation, metrics interpretation, startup output examples, and troubleshooting, see [ASPIRE_DASHBOARD.md](ASPIRE_DASHBOARD.md).

## Additional docs

- [DOCKER.md](DOCKER.md)
- [TESTING.md](TESTING.md)
- [SECURITY.md](SECURITY.md)
