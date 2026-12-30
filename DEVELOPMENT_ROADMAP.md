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
- [x] 40 nullable warnings (`CS8604`) where a service re-reads a row it just saved: fixed in Phase 14
- [x] `BCrypt.Net-Core` is unmaintained: replaced in Phase 12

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
Phases 1 to 15 are finished on the branch `claude/determined-noether-xkmim1`; 10 to 15 are not yet merged or deployed. There is no
Phase 16 yet. Before a merge: let the checks on GitHub run in a pull request, and take a backup, because a merge deploys. Before use:
the hospital confirms the money rules (Phase 13) and decides which messages patients get (Phase 15, off until then), and somebody
tries the real mail server. What remains open is listed under each phase as its known limits; the best next work is there too.

### Phase 6: pharmacy, inventory and billing
- [x] Dispensing takes from stock, once, in the same transaction (`StockLedger`). The pharmacy links a medication to a stock item on its Stock item page; without a link, dispensing works as before. When the records have too little, a reason is required and the shortage is listed under Stock to Check. Recorded stock goes below zero until it is corrected, so a delivery entered late makes it right by itself
- [x] Batches with expiry date: entered with a delivery or stock-in, used first to expire first or as chosen, never after they expire. Stock from before has no batch number and stays usable
- [x] Automatic charges (`VisitCharging`): one draft invoice per visit, in the transaction that records the care. Laboratory and imaging when ordered, medications when dispensed, the consultation when the visit is completed. The database allows one charge per order, prescription and visit. An Admin chooses the charge items under Automatic Charges; without them nothing is charged. A cancelled order comes off a draft; after issuing, accounts are told under To Invoice, as they are about missing prices and voided invoices
- [x] Dashboards no longer count draft invoices as outstanding
- [x] Printable receipt for each payment, with the balance right after it. Payments and invoices are signed by the signed-in user, and a payment cannot exceed the balance

Known limits of Phase 6:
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

## Phases 10 to 15

Baseline when this work began (commit `c93b350`): 552 tests, all passing with PostgreSQL and a browser.
Order: 10, 11, 12, 13, 14, 15. Each phase is finished when its criteria hold and are tested.

### Phase 10: backup and disaster recovery
See [BACKUP_AND_RECOVERY.md](BACKUP_AND_RECOVERY.md).
- [x] Backups run on a schedule of their own (systemd), next to the unchanged dump before each deploy
- [x] Database and uploaded files in one set, from one snapshot; encrypted with `age`, for a public key only
- [x] A set is complete and verified before it counts; a failed, interrupted or killed run never removes a good one
- [x] Expiry by day, week and month; one run at a time; a full disk is reported, not worked around
- [x] Optional copy off the server with restic, read back after each copy; tested with an S3-compatible store
- [x] Restores only into new, isolated databases and volumes. The recovery of the live system is a procedure by hand, which was carried out once on a copy of the production stack
- [x] `test-recovery.sh` in CI: a complete backup and restore with the application reading the result, and the failure cases
- [x] System Status page and bell for Admins; the application only reads times and sizes

Before it protects anything, **an operator has to set it up on the server**, keep the key safe and approve the recovery objectives.

Known limits of Phase 10:
- One backup a day by default, so up to a day can be lost. There is no continuous archiving.
- A recovery test needs the secret key, so it is not scheduled. System Status reminds after 90 days.
- Whoever takes over the server can delete the remote copies too, unless the storage forbids it (object lock).
- The backup needs the Docker names of the production stack, or settings that name others.

### Phase 11: hospital configuration
- [x] An Admin sets name, trading name, addresses, contact, registration and tax number, logo, footer and date display at `/settings`. Each save is checked, audited and adds a new version (`HospitalProfile`); nothing is overwritten
- [x] All printed documents carry them (`_DocumentBrand`, `_DocumentFoot`). An invoice points to the version it was issued with and a payment to the one it was recorded with, so both print the same later. Documents from before keep the former heading
- [x] One currency, written as its code ("USD 1,234.50") on all pages (`HospitalCurrency`). It is fixed by the first invoice, payment or purchase order in it; before that, existing amounts need a confirmation. Nothing is converted
- [x] Usual length of appointments and slots, how far ahead patients book, and separate notices for cancelling and rescheduling (`AppointmentPolicy`). Without them all stays as it was; staff are not limited by the rules for patients
- [x] The logo is judged by its bytes (PNG or JPEG), and stored file names cannot lead out of their folder

Known limits of Phase 11:
- Prescriptions, reports and summaries show the hospital's present details, also when an old one is printed again.
- Logos are not re-encoded, and a replaced one stays in storage for the documents that show it.
- Currencies with three decimals, such as KWD, are not offered: amounts are stored with two.
- Fields for typing a date or time, the calendar's headings and times that scripts add follow the browser or a fixed format, not the date display setting.
- A currency chosen by mistake cannot be changed in the application once it is fixed.

### Phase 12: accounts and authentication
- [x] `/users` for Admins (`AccountAdminService`): search, role and status, profile, email, activation, sign-out everywhere, new password, history, whether a patient's record is connected. The last active Admin stays, also when two Admins deactivate each other at the same moment
- [x] Forgotten passwords (`AccountRecoveryService`): a link by email, or one that an Admin hands over, which needs no email. Random, stored as a hash, works once, limited in time and to three an hour. The answer is the same for unknown accounts and is given before the account is looked up. The secret stands behind the `#` of the link, so no server logs it
- [x] Ended sessions: sign-in tokens carry `User.SessionStamp`. A new password, deactivation, a new authenticator app and "Sign out everywhere" change it. Tokens from before the upgrade stay valid until then
- [x] Everyone changes their own password at `/account`
- [x] Confirming email addresses, off by default: `Invite` asks, `Required` makes patients confirm before they ask to be connected to a record. Nobody is ever kept from signing in
- [x] `BCrypt.Net-Next` instead of the unmaintained `BCrypt.Net-Core`. Tests hold hashes made by the old library. No hash is changed, and the old library reads the new ones, so a rollback works
- [x] Sessions that survive a deploy (`SESSION_STORE=Database`): encrypted in the database with keys in a volume of the web app
- [x] Authenticator app (TOTP) for staff who want it, once the operator has set `MFA_KEY`: enrolment with QR code, ten recovery codes, reset by another Admin or by the operator
- [x] Email over SMTP with required encryption; off until configured. Development and tests write files instead

Known limits of Phase 12:
- Emails about accounts were not retried; since Phase 15 they are. The email that an Admin sends from an account is still sent at once, so the Admin sees whether it left.
- The role and the username of an account cannot be changed; a new account is needed.
- Nobody is obliged to use an authenticator app, and there is no "trust this device".
- Wrong passwords are limited (ten a minute per username) but not listed in the history of the account.
- The API sees all visitors under the address of the web app, so the audit log has no addresses of visitors.
- Real mail servers were not tried: the tests use a small server of their own, without encryption.

### Phase 13: financial operations
- [x] Refunds, in full or in part, and reversals of payments (`RefundService`): asked for with a reason, approved by somebody else, printed as a receipt. Payments are never changed; `PaymentAdjustments` beside them says what was taken back. Row locks and the id of the form keep simultaneous and repeated requests from giving back more than was paid
- [x] Approving a refund and confirming that the money went back are two steps. When it cannot be given back, a third record makes the payment count again
- [x] Credit notes for issued invoices, line by line (`CreditNoteService`), for cancelled services, wrong charges and other adjustments. A cancelled order that is credited in full is closed and never charged again
- [x] Cashier shifts (`CashierService`): opening cash, totals by method, expected and counted cash, explained differences, review by somebody else, printable report
- [x] Reports (`FinancialReportService`): daily collections, revenue by department and service, balances of patients and insurers with the age of the debt, refunds and credit notes, shifts
- [x] The reports page compares the totals of every invoice with its records and names those that differ. Tests prove that the reports add up to the transactions and to each other
- [x] PostgreSQL refuses to change or delete payments, their adjustments and the lines of credit notes
- [x] Rules for money at `/finance/rules` (Admins), with a history in the audit log

Decisions for the hospital to confirm. The first five are settings and start on the careful side:

| Question | Until decided |
| --- | --- |
| Up to which amount may accounts managers approve refunds and credit notes? | None: only Admins approve |
| May people approve what they asked for, or review their own shift? | No |
| May people give back cash that they took themselves? | No |
| Does cash need an open shift? | No. The collections report shows cash taken outside shifts |
| When is a debt old? | Groups of 30, 60 and 90 days from the day of issue |
| How do discount and tax of an invoice count when one line is credited? | Spread over the lines by price. Not a setting |
| On which day does revenue count? | The day of issue; credit notes on the day of approval. Not a setting |
| Who may take payments? | Admins and accounts managers, as before; not reception |

Known limits of Phase 13:
- Nothing is sent to a bank, card or mobile money provider. People return the money themselves and record the reference.
- An approved credit note cannot be taken back; a new invoice is needed.
- Cash that is taken to the bank or added during a shift cannot be recorded; it shows as a difference to explain.
- Balances are those of today, not of an earlier day. Every report covers at most a year.
- Voiding an invoice also takes it out of the revenue of its old period. It is refused once something was paid or credited.
- Invoices from before this release count on the day they were created, in the department their doctor is in now.
- The approval of a claim does not record a payment; insurers' money is entered as a payment, as before.

### Phase 14: performance
Numbers before and after, query plans and how to measure: [PERFORMANCE.md](PERFORMANCE.md).
- [x] The patient page shows counts and the ten latest appointments. Its other tabs load when opened (`/patients/{id}/records/{part}`), with ten records and a link to the list of that patient, which has search, order and pages. A count is given only to those who may read the list itself (`PatientRecordService`); a test compares the two
- [x] The pages of doctors and nurses work the same way
- [x] Dashboards, reports, HR and quality summaries and predictions count in the database (`AnalyticsService` and others). A test compares the sums of PostgreSQL with the records themselves
- [x] In pages, with search, filters and order: medications, stock items and their history, suppliers, doctors, nurses, employees, leave, equipment, maintenance, incidents, feedback and charge items. The API has a `search` for each next to the former full list, which stays for other programs
- [x] Forms look up medications, stock items, suppliers, equipment and employees by typing (`_SearchPick`) instead of loading all of them
- [x] Synthetic data of any size (`SyntheticHospital`), a measuring tool, and a test in CI that fails when a page reads more because there is more (`PageCostTests`)
- [x] Five indexes for the lists that open with the newest first (migration `NewestFirstIndexes`)
- [x] No nullable warnings, solved instead of silenced. One advisory remains (`ASPIRE010`, about an optional Aspire tool for local development)

Known limits of Phase 14:
- Times were measured with one person at a time on one machine. How many people the server can carry at once was not measured.
- The balances and revenue reports of finance read every open invoice, or every invoice of the period. Balances shows the 100 who owe the most until asked for everyone.
- Searching for text goes through the whole list in the database. Fast enough at the measured size; an index for it needs a PostgreSQL extension.
- Some pick lists still offer everything: staff, rooms, wards, laboratory panels, insurers, and the charge items on an invoice.
- A patient sees all their own appointments, prescriptions and visits in the portal on one page each.
- The migration builds its indexes while the API starts, which holds up writing to those tables for moments; longer with millions of rows.

### Phase 15: notifications and communication
- [x] Notifications per person (`Notices`, `NotificationService`), saved in the transaction of the change they tell about: appointments booked, moved, cancelled and near; requests for a patient record and their answers; decisions on leave, refunds and credit notes; stock shortages. Read and unread, history, "mark all as read", and a choice per kind at `/notifications/preferences`
- [x] The bell keeps the counts of work with its number. What happened to the person is a separate part with a dot. Patients have the bell too, without work
- [x] Nobody is told twice (unique event per person in the database), nobody is told what they did themselves, and nobody can read those of others
- [x] Outbox (`OutboxMessages`, `MessageDeliveryService`): written with the change, sent by a worker in the API, retried eight times, safe with several servers and after a crash. It holds no texts, addresses or secrets. Emails about accounts go through it as well
- [x] Emails and text messages about appointments, reminders a chosen number of hours before, and the answer to a request for a record. All off until an Admin ticks them. What changed before it was sent is not sent
- [x] Own words per message with a sample, limited to placeholders that cannot give away anything clinical
- [x] Patients say no to emails or text messages on their record, through staff or in the portal
- [x] Failed messages: list, "try again", "set aside", and a count under the bell of Admins
- [x] An interface for SMS providers with a local test provider that is refused outside Development

Decisions for the hospital:

| Question | Until decided |
| --- | --- |
| Which messages do patients get, by email or by text? | None |
| Did patients agree to be contacted? | Records start with yes, but nothing is sent before the first question is answered |
| How long before an appointment does the reminder come? | 24 hours, inside the application only |

Known limits of Phase 15:
- No SMS provider is connected; which one is for the hospital to choose.
- No real mail server was tried. Mail that a server accepts and later returns as undeliverable shows as sent.
- A message can arrive twice if the API stops at the moment it leaves.
- Walk-ins, a staff member setting "Confirmed", and lifting a no-show send nothing.
- Changing a doctor's hours tells nobody; appointments that no longer fit are listed for staff as before.
- Notifications and the outbox are never cleaned up. How long to keep them is for the hospital to decide.
- The bell loads with each page and when it is opened; there is no push.
- Messages are in English.

### After Phase 15: tariffs of medical aids
- [x] Tariffs (`TariffSchedules`, `TariffItems`, `TariffService`) at `/tariffs`: one per medical aid and date, with a currency and an exchange rate. A code is unique only within its list, so each has five: Medical, Hospital, Dental, Ancillary, Medicines
- [x] Upload of the Excel or CSV files as the medical aid sends them (`TariffFile`). It finds the columns itself, reads the amounts per plan, says which codes have no amount or are listed twice, and replaces only that one list
- [x] Charge items carry a tariff code beside the hospital's own price, and can be made from ticked codes at the tariff plus a percentage. No tariff ever changes a price
- [x] An insurer pays by one tariff for each period, a patient's policy has a plan. A claim goes by the tariff of the day the visit or stay began, and is refused when the policy had expired by then. An invoice shows, before a claim, what the insurer lists and what is charged above it
- [x] A claim keeps its lines, codes and amounts as they were when it was filed, and prints

The files belong to the medical aids and are not in this repository. Tests use made-up ones.

Known limits:
- The exchange rate is typed by hand and does not follow the market. The page shows the day it was entered.
- A stay during which a new tariff starts is claimed by the tariff of its first day.
- "Tariff pays up to" knows nothing of a member's benefits, limits, waiting periods or authorisations.
- Claims are printed, not sent; no medical aid's electronic interface is connected.
- PDF files are not read; they have to become Excel or CSV first.
- Codes that are priced by a rule ("cost + 40%", "by report") have no amount. The rule is shown.
- Diagnosis codes, practice numbers and modifiers are not on the claim.
- Medicines in the pharmacy's stock are not linked to tariff codes; their charge items are.

### After Phase 15: payments in another currency
- [x] Patients can pay in another currency, for example ZWG where the hospital works in USD, on days that have a rate for it (`ExchangeRates`, `ExchangeRateService`, `/finance/exchange-rates`). Invoices, balances, debts and reports stay in the hospital's currency
- [x] A payment keeps what was handed over and its rate; the invoice, the receipt and the collections report show both. A payment is refused when the rate was changed after the page was opened
- [x] Refunds go back in the currency of the payment at its own rate, and all parts together are exactly what was handed over
- [x] A cashier's drawer is opened and counted in each currency for itself, and a difference in one never hides in another

Known limits:
- The rate is typed by hand, for today only. Admins and accounts managers may enter it, the same people who take payments; every rate stays listed with the person who entered it.
- Change is given in the currency of the payment. A payment partly in one currency and partly in another is recorded as two.
- Gains and losses because a currency changed its worth after the payment are not worked out.
- Tariffs keep their own exchange rate; the day's rates are not used for claims yet.

### After Phase 15: PDF documents
- [x] Reports and papers are PDF files that the server makes with MigraDoc (`HospitalMS.Web/Documents`), instead of printed web pages: letterhead, running head, page numbers, key figures, charts, and tables whose head is repeated on each page. "Open PDF" shows them in the browser
- [x] The five financial reports, the four reports about the hospital and an overview of them; invoice, receipt, claim, refund, credit note and cashier report; laboratory and imaging report, prescription, visit and discharge summary
- [x] The balances report has every patient, not only the first hundred. A collections report over more than 31 days has one line for each day
- [x] Who may open one is decided by the API, as for the page

Known limits:
- PDFsharp stays on version 6.2, which has the MIT licence. From 6.5 on it is AGPL and needs a licence key.
- Scripts that join or reorder letters, such as Arabic, are not set correctly, and Chinese, Japanese and Korean characters are missing.
- The files are not tagged for screen readers. The web pages remain for that.
