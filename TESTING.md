# Testing Guide

## Unit tests

- Inherit from `UnitTestBase` for common setup and mock helpers.
- Use `CreateMock<T>()` for general mocks, `CreateRepositoryMock<TEntity>()` for repository doubles, and `CreateSystemStatusServiceMock()` or `CreateNotificationServiceMock()` for service doubles.
- Keep unit tests focused on business logic and verify expected mock interactions with `VerifyAllMocks()`.
- See `HospitalMS.Tests/UnitTests/SampleServiceTests.cs` for a working example.

## Integration tests

- Inherit from `IntegrationTestBase` to get an isolated EF Core in-memory database per test.
- Override `SeedAsync(HospitalDbContext context)` when test data should exist before each test.
- Use `CreateContext()` to open additional contexts against the same in-memory database when you want to verify persisted state separately from the write operation.
- See `HospitalMS.Tests/IntegrationTests/SampleRepositoryTests.cs` for an example repository test.

## Tests with PostgreSQL

Unique indexes, locks, the schema script and the complete portal workflows need a real database. Tests marked
`[PostgresFact]` are skipped unless `HOSPITALMS_TEST_POSTGRES` names a server on which they may create databases.
Each test creates its own and drops it again. CI always runs them.

```bash
docker run -d --name hospitalms-test -e POSTGRES_PASSWORD=postgres -p 5433:5432 postgres:16
```

```bash
HOSPITALMS_TEST_POSTGRES="Host=localhost;Port=5433;Username=postgres;Password=postgres" dotnet test
```

- `PostgresSchemaTests`: the schema on new and existing databases, and simultaneous requests.
- `PostgresInpatientTests`: admissions, nights and doses with simultaneous requests; `InpatientWorkflowTests` goes through the pages.
- `PostgresPharmacyTests` and `PostgresChargeTests`: stock, charges and payments with simultaneous requests.
- `PharmacyBillingWorkflowTests`: from prices and a delivery to dispensing, invoice and receipt, through the pages.
- `PostgresFinanceTests`: refunds, credit notes and shifts with simultaneous requests, and reports that must add up to the records;
  `FinanceWorkflowTests` goes through the pages.
- `StaffWorkflowTests`: a day at the clinic for reception, nurse, doctor and lab, through the real web app and API.
- `PortalWorkflowTests`: sign-up to cancellation through the real web app and API.

## Tests in a browser

`BrowserTests` drive Chrome or Chromium with Playwright against the running application. They need PostgreSQL as above and the
path of the browser; without it they are skipped. CI runs them.

```bash
export HOSPITALMS_TEST_BROWSER=/usr/bin/google-chrome
```

## PDF documents

`DocumentTests` makes each document with made-up data and reads its text again. To look at the design, let the tests write the files:

```bash
HOSPITALMS_TEST_DOCUMENTS=/tmp/documents dotnet test --filter DocumentTests
```

## Emails and text messages

Nothing is ever sent from tests or development. To see what would be sent, let the API write files (refused outside Development):

```bash
Email__Provider=Folder Email__Folder=/tmp/mail Email__From=no-reply@hospital.example Accounts__SiteUrl=https://localhost:5001 Sms__Provider=Folder Sms__Folder=/tmp/texts Sms__CountryCode=+263 dotnet run --project HospitalMS.API
```

`PostgresMessageTests` covers failures, retries, crashes and several servers with fake senders and a clock that the test moves;
`MessageWorkflowTests` goes through the pages with the real worker. `Messages:Worker=false` stops the worker, for tests that count queries.

## Performance
`PageCostTests` run with the PostgreSQL tests: a page may not read more because there is more in the database. For times, set
`HOSPITALMS_TEST_PERFORMANCE` to the file for the results; without it that test is skipped. Run it alone, on a machine that does nothing else:

```bash
HOSPITALMS_TEST_POSTGRES="Host=localhost;Port=5433;Username=postgres;Password=postgres" HOSPITALMS_TEST_PERFORMANCE="$PWD/measured.md" dotnet test HospitalMS.Tests -c Release --filter "FullyQualifiedName~PageMeasurements"
```

[PERFORMANCE.md](PERFORMANCE.md) has the results so far.

## Recovery test

`deploy/backup/test-recovery.sh` makes backups of a synthetic installation in Docker, restores them and tries what can go wrong. CI runs it
in its own job. See [BACKUP_AND_RECOVERY.md](BACKUP_AND_RECOVERY.md#for-developers).

## Test fixtures and helpers

- `TestFixtures.cs` contains reusable patient and user factories plus database option helpers.
- `MockFactories.cs` contains reusable repository and service mock builders.

## Running tests

```bash
dotnet test
```

## Running tests with coverage

```bash
dotnet test --collect:"XPlat Code Coverage"
```

The test project already references `coverlet.collector`, so the coverage report is produced automatically when collection is enabled.
