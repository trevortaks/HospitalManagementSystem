# Development roadmap

Plan and progress towards a production-ready HospitalMS. Update it at the end of every phase.
HospitalMS is single-tenant and **live**: every push to `main` deploys (see [DEPLOYMENT.md](DEPLOYMENT.md)),
so schema changes must be additive and old configuration must keep working.

## Starting point (28 December 2026)

What the code actually did when this work began, against what was reported:

| Reported | Found |
| --- | --- |
| 194 passing tests | 306 passing tests |
| EF Core Relational 10.0.8 conflicts with newer EF Core | Already resolved consistently (10.0.16), but through floating `10.0.*` versions |
| Aspire Dashboard vulnerability | Confirmed: Aspire 9.5.2, critical, plus MessagePack and YamlDotNet |
| `SECURITY_ASSESSMENT.md` lists open remediation | The file is not in the repository or its history. Phase 2 was reviewed from the code instead |
| Public registration creates Patient accounts | There was no public registration. `/auth/register` created the first Admin only; every other account came from an Admin |
| Role selection on public registration | Not present. The role list is shown to signed-in Admins only |
| No global anti-forgery validation | Already in place, with tests |
| Portal calls `GET /api/users` and `POST /api/appointments` | Already fixed: it used `/api/staff` and `POST /api/portal/appointments` |
| Account linking incomplete | Confirmed: only an Admin could link, and only while creating the account |
| Unintended executable-bit changes | None in the working tree or history |

## Phases

Phase 1, 2 and 3 are the current milestone.

### Phase 1: build stability and dependencies
- [x] Exact versions in `Directory.Packages.props`; EF Core 10.0.16 with Npgsql provider 10.0.4
- [x] Aspire 9.5.2 to 13.6.5; vulnerable indirect packages overridden. The scan reports none
- [x] CI on pull requests: restore, vulnerability scan, build, tests with PostgreSQL. The deploy runs the same job
- [ ] 40 nullable warnings (`CS8604`) where a service re-reads a row it just saved
- [ ] `BCrypt.Net-Core` is unmaintained; `BCrypt.Net-Next` reads the same hashes. Needs a test with existing hashes

### Phase 2: security and authentication
In progress.

### Phase 3: patient onboarding and portal
In progress.

### Phase 4: appointment scheduling
- [ ] Doctor working hours, leave and unavailable dates (HR leave requests exist but do not affect booking)
- [ ] Slot generation and availability views
- [ ] Overlap, past-date and duration rules for **staff** bookings (`AppointmentService.CreateAsync` checks nothing)
- [ ] Database protection against double booking: a PostgreSQL exclusion constraint. Existing overlaps must be found first, or creating it fails at startup
- [ ] A hospital time zone setting. Staff pages show UTC
- [ ] Statuses Checked In, In Triage and Waiting for Doctor, with enforced transitions. Recording vitals currently jumps to `InProgress`

### Phase 5: outpatient workflow
- [ ] Walk-in registration, reception check-in and waiting queue
- [ ] Results review and acknowledgement; follow-up booking from a consultation
- [ ] Work queues for lab, imaging, pharmacy, reception and accounts (doctor, nurse, admin and patient dashboards exist)

### Phase 6: pharmacy, inventory and billing
- [ ] Dispensing does not touch stock: `Medication` and `InventoryItem` are not linked
- [ ] Batch and expiry tracking
- [ ] Automatic consultation, lab, imaging and medication charges, with protection against duplicates
- [ ] Payment receipts (partial payments and concurrent payments already work)

### Phase 7: inpatient
- [ ] Admission, inpatient notes, medication administration, ward rounds, accommodation charges, discharge summary (bed allocation, transfer and discharge exist)

### Phase 8: database and tests
- [ ] The schema is raw SQL in `DataAccessExtensions.cs`. The EF migrations are stale: their snapshot still has a Tenant table. Create a baseline migration that existing databases record without running
- [ ] Browser tests with Playwright; concurrent booking and payment tests on PostgreSQL

### Phase 9: UI
- [ ] Search, sorting and pagination on long lists (patients and appointments load every row)
- [ ] Unified patient timeline; receipts and clinical documents for print (invoices print already)
- [ ] The notification bell in the top bar does nothing
