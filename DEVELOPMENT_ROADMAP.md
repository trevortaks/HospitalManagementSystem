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
Details are in [SECURITY.md](SECURITY.md).
- [x] No signing secret in tracked files; missing or published secrets stop the applications
- [x] First Admin needs a setup password; staff accounts only from an Admin; account and password rules
- [x] Public sign-up creates Patient accounts only, without access to any record
- [x] Deactivated accounts lose access at once; the last active Admin cannot be deactivated
- [x] CORS closed by default; session cookie `Secure` and `SameSite=Lax`; every API endpoint needs an account by default
- [x] Diagnostics limited to Admins. Dispensing, bed discharge and manual audit entries record the signed-in user
- [x] Tests list every anonymous endpoint and page, and check that roles are refused
- [ ] Payments, purchase orders, lab, imaging and bed admission still take "performed by" from the form. The audit trail does record the real user
- [ ] Email verification and password reset: there is no mail service yet
- [ ] A page to deactivate accounts (`POST /api/users/{id}/toggle-active` exists)
- [ ] Sessions are in memory, so a deploy signs everyone out
- [ ] Sign-up has rate limits but no CAPTCHA

### Decided on the way
- Reception, not only Admins, may link accounts, because reception sees the identity document. Only Admins may undo it.
- Patients may cancel or move an appointment until 2 hours before it starts, and book up to 180 days ahead (`PortalService`).

### Phase 3: patient onboarding and portal
- [x] Request, identity check, approval, refusal and removal of links between accounts and records
- [x] Page for accounts without a record, for new and existing patients
- [x] Doctor directory with name and specialization only
- [x] Booking, cancelling and rescheduling, always for the signed-in patient; no overlap with the doctor's or the patient's appointments
- [x] Upcoming appointments and history, in the reader's own time zone
- [x] Staff notes on appointments are no longer sent to the portal
- [x] Workflow tests through web, API and PostgreSQL
- [ ] Tell patients by email or SMS when they are linked or an appointment changes: needs a mail or SMS service
- [ ] Portal bookings take turns on PostgreSQL, but staff bookings can still overlap them (first item to do in Phase 4)

**Resume here:** Phase 4, starting with the rules for staff bookings.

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
- [ ] Browser tests with Playwright in CI; concurrent payment tests on PostgreSQL (concurrent portal booking is covered)

### Phase 9: UI
- [ ] Search, sorting and pagination on long lists (patients and appointments load every row)
- [ ] Unified patient timeline; receipts and clinical documents for print (invoices print already)
- [ ] The notification bell in the top bar does nothing
