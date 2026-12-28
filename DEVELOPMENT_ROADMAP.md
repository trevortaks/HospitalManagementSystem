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

Phases 1 to 4 are done, apart from the open items listed under them.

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

### Phase 4: appointment scheduling
- [x] One set of booking rules for staff and patients (`AppointmentBooking`): active doctor, known patient, type, 5 minutes to 8 hours, not in the past (staff: at most 15 minutes ago, for walk-ins), at most two years ahead (patients: 180 days), no overlap for the doctor or the patient
- [x] Database protection against double booking: exclusion constraints `EX_Appointments_DoctorTime` and `EX_Appointments_PatientTime`, and a concurrency check on every appointment change
- [x] Doctors' weekly hours, including split and night shifts, and time off (`/doctors/{id}/schedule`). An admin or the doctor in person changes them. Approved HR leave blocks booking too. A doctor without hours can be booked at any time, as before
- [x] Free times in the staff and patient booking and rescheduling forms, and a weekly calendar (`/appointments/calendar`)
- [x] Booked appointments that no longer fit the hours or time off are listed on the schedule page, with a warning on the calendar
- [x] Hospital time zone, `HOSPITAL_TIME_ZONE` in `.env` (setting `Hospital:TimeZone`; empty means UTC). Staff pages show and take hospital time; the patient portal shows the time of the patient's device
- [x] Statuses `CheckedIn`, `InTriage` and `WaitingForDoctor`, with allowed moves and roles in `AppointmentTransitions`. The first vitals now send the patient to `WaitingForDoctor`, no longer straight to `InProgress`
- [ ] Before using working hours on the live site, set `HOSPITAL_TIME_ZONE`, or the hours are read as UTC
- [ ] After the first deployment, look for `EX_Appointments_` warnings in the API log. They mean old open appointments overlap, so the constraint was not created; the services still check. Complete or cancel those appointments, then restart the API
- [ ] Patients are not told when their appointment has to move; there is no email or SMS service yet
- [ ] Appointment lists show the doctor's username, not the full name

**Resume here:** Phase 5, starting with walk-in registration and a waiting queue for the front desk, on top of the new statuses.

### Phase 5: outpatient workflow
- [ ] Walk-in registration and a waiting queue for reception (check-in exists in the appointments list)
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
