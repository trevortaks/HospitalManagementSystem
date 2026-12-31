# Hospital Management System

HospitalMS is a .NET solution with an Aspire AppHost for local orchestration, an MVC web front end, an API, shared service defaults, and a PostgreSQL dependency.

## Local development

### Aspire dashboard

Run the local stack with:

```bash
dotnet run --project HospitalMS.AppHost
```

Default local endpoints:

- Aspire dashboard: http://localhost:18888
- Web: http://localhost:5001
- API: http://localhost:5002
- PostgreSQL: localhost:5432

The dashboard surfaces resource state, health checks, environment variables, logs, traces, and metrics for all locally orchestrated services.

For dashboard navigation, metrics interpretation, startup output examples, and troubleshooting, see [ASPIRE_DASHBOARD.md](ASPIRE_DASHBOARD.md).

No secret needs to be set up for this. Open `/auth/register` to create the first Admin account.

## The outpatient day

| Who | Page | What happens there |
| --- | --- | --- |
| Reception | `/reception` | Check-in, walk-ins, no-shows and cancellations |
| Nurse | `/triage` | Vitals, notes, hand-over to the doctor |
| Doctor | `/doctor-queue` | Consultation, orders, results to review, follow-up, completion |
| Lab, imaging, doctors | `/results` | Orders waiting, results and their review |
| Pharmacy | `/prescriptions/queue`, `/inventory/checks` | Dispensing from stock; shortages and batches that expire |
| Accounts | `/billing/unbilled` | Drafts to issue, charges that need a decision, finished encounters without an invoice |
| Accounts | `/finance/refunds`, `/finance/credit-notes` | Refunds, reversed payments and credit notes: asked for on the invoice, approved, printed |
| Accounts | `/finance/cashier` | Own cash shift: open, count, close; `/finance/shifts` for review and reports |
| Accounts | `/finance/exchange-rates` | The day's rates at which patients may pay in another currency |
| Accounts | `/finance/reports` | Collections, revenue, outstanding balances, corrections and shifts |
| Admins | `/finance/rules` | Who approves refunds, cash rules, payment methods, age groups of debts |
| Everyone who books | `/appointments/calendar` | Day, week and month, with free times |
| Admins | `/settings` | Hospital details, logo, currency, date display, appointment rules, the prefix of patient numbers and time zone |
| Admins | `/users` | Accounts: search, profile, activation, new passwords, sessions, history |
| Everyone | `/account` | Own password, confirming the email address, authenticator app |
| Everyone | `/notifications` | What happened to oneself, and which of it to be told; the bell also shows the work that waits |
| Admins | `/settings/messages`, `/messages` | Which emails and text messages patients get, their words, and what became of each |
| Admins | `/system-status` | Whether the backups are in order |
| Admins, accounts | `/tariffs` | What medical aids pay per code: Admins upload their files, make charge items from the codes and set the exchange rate; the insurer's tariff is chosen at `/insurance/providers`, and an invoice shows what is charged above it |
| Admins | `/billing/automatic-charges` | Which charge item each consultation, test, examination medication and night in the hospital puts on the draft invoice |
| Nurses, doctors | `/inpatients` | Admission, notes, medication, transfer, discharge summary; `/inpatients/medication` lists the doses due per ward |
| Admins, doctors | `/schedules` | Working hours, breaks and days off |

A visit goes from Scheduled (or Confirmed) to Checked in, In triage, Waiting for doctor, In progress and
Completed, or ends as Cancelled or No show. `AppointmentLifecycle` holds the rules and who may make each change.

## Additional docs

- [DOCKER.md](DOCKER.md)
- [DEPLOYMENT.md](DEPLOYMENT.md)
- [BACKUP_AND_RECOVERY.md](BACKUP_AND_RECOVERY.md)
- [TESTING.md](TESTING.md)
- [PERFORMANCE.md](PERFORMANCE.md)
- [SECURITY.md](SECURITY.md)
- [DEVELOPMENT_ROADMAP.md](DEVELOPMENT_ROADMAP.md)
