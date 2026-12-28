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
- [x] Lab orders and results, imaging, prescriptions and vitals are signed with the signed-in user; only an Admin may name another doctor
- [x] Payments, purchase orders and bed admission are signed with the signed-in user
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
- [x] Portal and staff bookings use the same check and take turns on PostgreSQL (done in Phase 4)

### Phase 4 and 5 plan
Baseline when this work began: 386 tests, 374 passing and 12 skipped without PostgreSQL, 386 passing with it.

| # | Milestone | Where |
| --- | --- | --- |
| 1 | One scheduler for every path that books, moves or revives an appointment | `AppointmentScheduler` |
| 2 | PostgreSQL: one queue per doctor and per patient, conflict report, staged exclusion constraint | `AppointmentScheduler`, `AppointmentOverlapGuard` |
| 3 | Doctor schedules, breaks, date changes and approved leave | `DoctorScheduleService`, `AvailabilityService` |
| 4 | Hospital time zone; times stay in UTC in the database | `HospitalClock` |
| 5 | Free times and calendar | `AvailabilityService`, `/appointments/calendar` |
| 6 | Status rules and history | `AppointmentLifecycle` |
| 7 | Reception, triage, doctor and department queues; results review; patient timeline | Phase 5 |

### Phase 4: appointment scheduling
- [x] One check for every path that books, moves or revives an appointment: overlaps, length, past times, working hours
- [x] Simultaneous requests take turns per doctor and per patient on PostgreSQL; tested there
- [x] Overlap report for Admins (`/appointments/overlaps`) and an optional exclusion constraint. It is **off** until someone sets `OVERLAP_CONSTRAINT` (see [DEPLOYMENT.md](DEPLOYMENT.md))
- [x] Weekly hours with several periods and breaks, days off, other hours, approved leave; doctors without hours stay bookable
- [x] Appointments that no longer fit the hours are listed at `/schedules/affected`. Nothing is moved or cancelled automatically
- [x] Hospital time zone, chosen by an Admin at `/settings` (until then `HOSPITAL_TIME_ZONE`, or else UTC); patients also see their own time
- [x] Free times for reception, staff and portal; calendar by day, week and month
- [x] Status rules in one table (`AppointmentLifecycle`) with a history of who, when and why

### Phase 5: outpatient workflow
- [x] Reception (`/reception`): check-in, walk-ins, queue numbers, new patients, cancellations and no-shows
- [x] Triage (`/triage`): vitals, notes, hand-over to the doctor
- [x] Doctor queue (`/doctor-queue`): consultation, orders, results, follow-up, completion
- [x] Results (`/results`) with review by a doctor; a newer lab result needs review again
- [x] Accounts see finished encounters without an invoice (`/billing/unbilled`). Nothing is charged automatically
- [x] Patient timeline for staff, limited to what each role may open, and "My Visits" for patients

### Known limits of Phases 4 and 5
- Boards refresh every 60 seconds; there is no push.
- Triage marks vitals outside the existing age ranges but sets no priority. Priorities need approved clinical rules.
- Patients see appointments, encounters and prescriptions in the timeline. Whether to release lab and imaging results is for the hospital to decide.
- "Undo check-in" gives a new queue number at the next check-in.

### Resume here
Phases 1 to 9 are finished. What remains open is listed under each phase as its known limits.

### Phase 6: pharmacy, inventory and billing
- [x] Dispensing takes from stock, once, in the same transaction (`StockLedger`). The pharmacy links a medication to a stock item on its Stock item page; without a link, dispensing works as before. When the records have too little, a reason is required and the shortage is listed under Stock to Check. Recorded stock goes below zero until it is corrected, so a delivery entered late makes it right by itself
- [x] Batches with expiry date: entered with a delivery or stock-in, used first to expire first or as chosen, never after they expire. Stock from before has no batch number and stays usable
- [x] Automatic charges (`VisitCharging`): one draft invoice per visit, in the transaction that records the care. Laboratory and imaging when ordered, medications when dispensed, the consultation when the visit is completed. The database allows one charge per order, prescription and visit. An Admin chooses the charge items under Automatic Charges; without them nothing is charged. A cancelled order comes off a draft; after issuing, accounts are told under To Invoice, as they are about missing prices and voided invoices
- [x] Dashboards no longer count draft invoices as outstanding
- [x] Printable receipt for each payment, with the balance right after it. Payments and invoices are signed by the signed-in user, and a payment cannot exceed the balance

Known limits of Phase 6:
- Amounts have no currency sign, except for the `$` on the stock, purchasing and revenue pages. There is no currency setting.
- Medications are charged by quantity dispensed; there is no price per box.
- There are no refunds: an issued invoice can be voided, but a payment cannot be taken back in the system.
- A service that is no longer wanted after the invoice was issued is listed for accounts, who decide by hand.

### Phase 7: inpatient
- [x] Stays (`/inpatients`): admission by an Admin, doctor or nurse. A stay owns one inpatient encounter, so orders, prescriptions, vitals and the draft invoice work as for a visit. The database allows one current stay per patient and one patient per bed
- [x] Ward round notes by doctors and nursing notes by nurses. Notes are never changed, only corrected with another note
- [x] Medication round (`/inpatients/medication`): staff set the times of each prescription, nurses and doctors record each dose as given, refused or withheld with a reason. A wrong record stays visible, crossed out
- [x] Discharge in two steps: a doctor approves the discharge summary, then a nurse records that the patient has left, which frees the bed for cleaning. An open bill is shown and does not block. This replaces the one-click discharge
- [x] Nights at the price of the ward type (`InpatientStay`), once an Admin has set one: the ward where the patient was at midnight, at least one night. They go on the draft invoice at approval, and later nights when the patient leaves
- [x] Printable discharge summary; past stays with search
- [x] Patients who already had a bed are listed until someone registers their stay

Known limits of Phase 7:
- "Overdue" only means that the time has passed. There are no reminders and no clinical rules on doses.
- Recording a dose does not take from stock; dispensing does.
- If an approval is withdrawn, nights already charged stay on the invoice; they are not charged again.
- Patients do not see their stays or discharge summaries in the portal. Whether to release them is for the hospital to decide.

### Phase 8: database and tests
- [x] Migrations describe the real database. `Baseline` runs the former start-up script once, on empty and older databases alike; later changes are normal EF Core migrations (see [DEPLOYMENT.md](DEPLOYMENT.md))
- [x] The model has the real names of constraints and indexes, and the check rules. Tests compare the migrations with the model, table by table, and fail when a model change has no migration
- [x] 55 indexes on foreign keys that were missing
- [x] Browser tests in CI (`BrowserTests`): each menu page for each role on a phone-sized screen, and a hospital stay with its dialogs. Script errors, failed requests and pages that scroll sideways fail the build
- [x] Simultaneous payments are tested on PostgreSQL (since Phase 6)

Known limits of Phase 8:
- Column defaults of the first tables exist only in the database. The application always sends a value.
- Two unique indexes depend on old data being correct (`LateIndexes`), so they are tried at every start instead of in a migration.
- The browser tests cover the menu and one workflow; the other workflows are tested through their forms, without scripts.

### Phase 9: UI
- [x] Search, sorting and paging in the database (`ListQuery`, `Paging`) for patients, encounters, prescriptions, the dispense queue, lab orders, imaging requests, invoices and purchase orders. The links keep the search and the order. The audit log is paged too, and its days are days in the hospital
- [x] Printable laboratory report, imaging report, prescription and visit summary. Internal notes are left out; the visit summary has the same notes as the patient portal. A prescription that is no longer active says so
- [x] The bell shows how much work waits for the signed-in person, by role, and leads to it. It holds numbers, no names
- [x] New encounters ask for the patient with the search box instead of a list of all patients
- [x] Doctors and other staff are shown by name instead of username on encounters, orders, reports and prescriptions

Known limits of Phase 9:
- The bell is counted when a page loads and when it is opened. Nothing is stored, sent or marked as read.
- Short lists that staff keep themselves (medications, stock items, suppliers, wards, staff) still load whole.
- A patient's own page and the doctors' dashboard still load all of that patient's or doctor's records.
- Printed documents carry the name "Hospital Management System"; there is no setting for the hospital's name and address.
