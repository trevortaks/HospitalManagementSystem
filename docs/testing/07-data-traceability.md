# Test data and traceability (sections 13 and 14)

[Contents](README.md)

## 13. Test data requirements

All people, numbers and organisations below are invented. Never copy real patients into a test system.

**Accounts.** Each uses its own password of at least 10 characters, kept in the team's password manager, not in this document.

| Account | Role | Purpose |
| --- | --- | --- |
| qa.admin, qa.admin2 | Admin | Two people for approval tests |
| qa.doctor, qa.doctor2 | Doctor | Own and other doctor's work; both with weekly hours Monday to Friday 08:00–16:00, 30-minute slots |
| qa.doctor3 | Doctor, inactive | Unavailable doctor, blocked sign-in |
| qa.nurse, qa.nurse2 | Nurse | Triage and ward, parallel dose entry |
| qa.reception | Receptionist | Registration, booking, check-in, portal links |
| qa.pharm | Pharmacist | Dispensing, stock |
| qa.lab | LabTechnician | Laboratory |
| qa.radio | Radiologist | Imaging |
| qa.accounts, qa.accounts2 | AccountsManager | Cashier and second person |
| qa.hr | HRManager | Staff records and leave |
| qa.patient (TP-11), qa.patient2 (TP-12) | Patient | Two linked portal accounts for isolation tests |
| qa.newportal | Patient | Not linked to a record |

**Patients**

| ID | Name | Born | MRN | Use |
| --- | --- | --- | --- | --- |
| TP-01 | Tariro Testperson | 12 Apr 1990 | QA-1001 | New patient, not in the system yet |
| TP-02 | Blessing Sample | 30 Sep 1985 | QA-1002 | Existing outpatient |
| TP-03 | Blessing Sample | 30 Sep 1985 | QA-1003 | Duplicate of TP-02 with another MRN |
| TP-04 | Unknown Emergency-One | 1 Jan 1980 (estimated) | QA-1004 | Emergency, identity unknown |
| TP-05 | Rudo Example | 17 Feb 1958 | QA-1005 | Inpatient in bed G1, diabetic |
| TP-06 | Farai Mockdata | 5 Nov 1979 | QA-1006 | Medical aid, active policy POL-6001 with IP-01 |
| TP-07 | Chipo Fictitious | 21 Jul 1992 | QA-1007 | Medical aid, policy POL-7001 expired yesterday |
| TP-08 | Kuda Placeholder | 8 Mar 1988 | QA-1008 | Self-paying |
| TP-09 | Anesu Dummy | 1 Jun 2024 | QA-1009 | Child, for age-based vital ranges |
| TP-10 | Nyasha Specimen | 14 Dec 1995 | QA-1010 | Penicillin allergy |
| TP-11 | Tatenda Portal | 9 Jan 1999 | QA-1011 | Linked to qa.patient |
| TP-12 | Ruvimbo Portal | 3 Oct 1983 | QA-1012 | Linked to qa.patient2 |
| TP-13 | Simba Closed | 26 May 1941 | QA-1013 | Last stay ended with type Died |
| TP-14 | Loveness Return | 19 Aug 1950 | QA-1014 | Discharged Home 10 days ago, for readmission |

Emails use `@example.test`; phone numbers use a range the hospital owns for tests, never a real subscriber.

**Medication and stock**

| Medication | Stock item | Stock | Use |
| --- | --- | --- | --- |
| M-01 Paracetamol 500 mg tablet | ST-01 | Batch P1: 20, expires in 30 days. Batch P2: 100, expires in 300 days | Available; first expiry first |
| M-02 Amoxicillin 500 mg capsule | ST-02 | 100 | Penicillin group, allergy test |
| M-03 Morphine 10 mg injection | ST-03 | 10 | Controlled substance |
| M-04 Insulin 100 IU/ml | ST-04 | 0 | Unavailable |
| M-05 Cough syrup 100 ml | ST-05 | Batch C1: 15, expired yesterday | Expired only |
| M-06 Vitamin C 250 mg | none | none | Not linked to stock |
| M-07 Old tablet | none | none | Inactive |

**Beds.** Ward W-01 General: G1 Occupied (TP-05), G2 and G7 Available, G3 Cleaning, G4 OutOfService, G5 Reserved, G6 Available (Isolation). Ward W-02 ICU: I1 Available. Ward W-04 General: inactive.

**Prices** (currency as set): CONS-OUT 50.00, LAB-FBC 20.00, LAB-GLU 10.00, IMG-XR 80.00, NIGHT-GEN 100.00, NIGHT-ICU 400.00, PAR-TAB 0.50 for each tablet of M-01, OLD-01 inactive. The automatic prices for outpatient consultation, both lab panels, XRay, General and ICU nights and M-01 use these. CT and M-02 have no price, on purpose.

**Lab panels.** FBC Full blood count and GLU Glucose active; OLDP inactive.

| Invoice | State | For | Amounts |
| --- | --- | --- | --- |
| INV-A | Draft | TP-08 | One line of 50.00 |
| INV-B | Issued | TP-08 | 100.00, nothing paid |
| INV-C | PartiallyPaid | TP-08 | 100.00, 60.00 paid in cash by qa.accounts |
| INV-D | Paid | TP-08 | 100.00 paid by card |
| INV-E | Issued | TP-06 | 150.00, for claims |

**Prescriptions.** RX-01 valid (M-01, 1 tablet three times a day, 5 days, 15 to dispense); RX-02 Dispensed; RX-03 Cancelled; RX-04 invalid data (blank dose, -3 days); RX-05 M-02 for TP-10; RX-06 M-04 for TP-02.

**Others.** Insurers IP-01 Sample Health Fund (active), IP-02 Former Fund (inactive). Suppliers SU-01 Example Medical Supplies (active), SU-02 Old Supplies (inactive). Purchase orders PO-01 Draft by qa.pharm (100 of ST-04 at 4.00), PO-02 Submitted, PO-03 Approved (50 of ST-01), PO-04 Received. Rooms and equipment: OT-1 OperatingTheatre, XR-1 X-ray machine Active.

**Payments.** Successful: 40.00 cash on INV-C. Failed: 0, -5, 10.005, 40.01 on INV-C, and an unknown method. The system has no payment gateway, so a failed card or mobile payment is tested as a payment that is not recorded, or recorded and reversed.

### How to prepare and reset

1. Create an empty test database and start the release under test.
2. Enter the master data (E2E-15 is the first test of this), then accounts, patients, stock, beds and invoices.
3. Dump the database as the *baseline*. Restore it before every cycle, and before cases that need a named record in its first state.
4. Dates such as "expired yesterday" are relative. Make the data new, or correct these dates, at the start of a cycle.
5. Large volumes for the non-functional tests come from the invented hospital of the `PageMeasurements` tool.

### Test environment

| Item | Need |
| --- | --- |
| Application | Same images and settings as production, own database and secrets, own address |
| Clients | Two or more browsers or computers for tests with two people; tablet and phone |
| Tools | API client, database client with a read-only user, load tool, accessibility checker, test mailbox |
| Clock | A machine whose time can be changed, for midnight, expiry and idle-time tests |

## 14. Requirements traceability matrix

The IDs were made for this plan. *Class* is explained in section 2.

| Requirement | Class | Description | Source | Test cases |
| --- | --- | --- | --- | --- |
| PAT-01 | Confirmed | A patient is registered with a medical record number (MRN, at most 32 characters), first and last name, birth date and email; other details are optional. | Patients form, PatientService, database column length | ROL-REC-01, PAT-001, PAT-002 |
| PAT-02 | Confirmed | An MRN belongs to one patient only. | Unique index on Patients.MedicalRecordNumber | PAT-003, DAT-01 |
| PAT-03 | Assumed | Registration refuses impossible data (blank names, future birth date, malformed email) with a message at the field. | Normal practice; to be confirmed | PAT-005, NEG-10, DAT-02 |
| PAT-04 | Confirmed | Patients are found by name or MRN in a paged list. | PatientsController search and page | PAT-006 |
| PAT-05 | Confirmed | Patient details, next of kin, allergies, chronic conditions and contact choices can be corrected by Admin, Doctor, Nurse and Receptionist. | Patients edit page, role matrix | PAT-007, PAT-008, PAT-009, PAT-016 |
| PAT-06 | Confirmed | A patient with any history cannot be deleted; one without history can. | Restrict foreign keys | PAT-012, PAT-013, DAT-05 |
| PAT-07 | Confirmed | The patient page and timeline show each role only the record types it may see. | PatientRecordCounts, PatientTimelineService | ROL-REC-02, PAT-010, SEC-10 |
| PAT-08 | Recommended | Registration warns about a likely duplicate (same name, birth date or phone). | Not in the system | PAT-004 |
| PAT-09 | Recommended | Two records of one person can be merged without losing history. | Not in the system | PAT-011 |
| PAT-10 | Recommended | A patient record can be deactivated or marked deceased, which stops bookings and admissions. | Not in the system | PAT-014, NEG-22 |
| PAT-11 | Recommended | An unidentified emergency patient can be registered quickly with a temporary identity. | Not in the system; birth date and email are compulsory | PAT-015, E2E-03 |
| APT-01 | Confirmed | Admin, Doctor and Receptionist book, edit, reschedule and cancel appointments of 5 to 480 minutes, at most 5 years ahead and not in the past. | AppointmentService, AppointmentRules | ROL-REC-01, APT-001, APT-004, APT-006, APT-012, NEG-11 |
| APT-02 | Confirmed | A doctor and a patient cannot have two overlapping active appointments, also with parallel requests. | AppointmentService with advisory locks | APT-002, APT-003, APT-011, NEG-01, INT-01, DAT-06 |
| APT-03 | Confirmed | Appointments are refused on a doctor's leave, time off or outside working hours; a doctor without hours can be booked at any time. | DoctorScheduleService | APT-005, INT-14 |
| APT-04 | Confirmed | Status changes follow the fixed transition table, with allowed roles and a reason where marked. | AppointmentTransitions | APT-008, APT-009, REC-001, REC-004, TRI-005, E2E-01, NEG-12 |
| APT-05 | Confirmed | A visit can only be checked in or progressed on its own day or within 12 hours. | AppointmentService | APT-010 |
| APT-06 | Confirmed | Every status change is kept with time, person and reason. | AppointmentStatusHistory | INT-16 |
| APT-07 | Confirmed | Cancelling needs a reason, frees the slot and cannot be undone; a recent no-show can be reinstated. | AppointmentTransitions | APT-007, APT-008 |
| APT-08 | Confirmed | Two people editing the same appointment do not overwrite each other. | Row version (xmin) | APT-006, DAT-08 |
| APT-09 | Confirmed | A visit that took place cannot be deleted. | AppointmentService | APT-013 |
| SCH-01 | Confirmed | Admins manage every doctor's weekly hours, slots and date changes; a doctor only their own; reception enters date changes. | DoctorSchedulesController | SCH-001, SCH-002, SCH-003, SCH-004 |
| SCH-02 | Confirmed | Appointments affected by leave or changed hours are listed for rescheduling. | /schedules/affected | APT-005, SCH-003, HR-003, E2E-14, INT-14 |
| SCH-03 | Confirmed | A doctor can share a private calendar feed and replace or switch off its link. | CalendarFeedController | SCH-005, INT-16, SEC-19 |
| REC-01 | Confirmed | A walk-in is checked in at once with a daily queue number; a second active visit with the same doctor on the day is refused. | VisitQueueService, WalkIn endpoint | ROL-REC-01, REC-002, REC-003, E2E-02, NEG-02 |
| REC-02 | Confirmed | The reception, triage and doctor boards show the same visit in the right column as its status changes. | VisitsController | REC-001, REC-005, INT-02, INT-15 |
| REC-03 | Recommended | Emergency patients go ahead of the normal queue. | Not in the system; queue order is by arrival only | REC-006, E2E-03 |
| TRI-01 | Confirmed | A nurse takes the patient into triage, records pre-consultation vitals within fixed limits, and sends them to the doctor. | AppointmentVitalsService | ROL-NUR-01, TRI-001, TRI-002, TRI-004, INT-02 |
| TRI-02 | Confirmed | Vitals outside the normal range for the patient's age are marked on screen. | VitalRanges | TRI-003 |
| TRI-03 | Recommended | An acuity level is recorded and orders the doctor's queue. | Not in the system | REC-006 |
| ENC-01 | Confirmed | Starting the consultation opens an encounter for the appointment; at most one is open for it. | EncounterService, unique index | ENC-001, ENC-006, ENC-008, NEG-04 |
| ENC-02 | Confirmed | Notes, diagnoses (code, type, description) and vitals are recorded on an open encounter. | EncounterService | ROL-DOC-01, ENC-002, ENC-005, ENC-007 |
| ENC-03 | Confirmed | A closed encounter cannot be changed. | EncounterService | ENC-004, DAT-10 |
| ENC-04 | Confirmed | Completing the visit closes the encounter and charges the consultation when it is priced. | AppointmentService, VisitChargeService | ENC-003, E2E-01, INT-06 |
| ENC-05 | Assumed | The attending doctor is an active user with the Doctor role, and clinical values are plausible. | Normal practice; to be confirmed | ENC-005, ENC-006 |
| ENC-06 | Assumed | Orders and prescriptions belong to the patient of the encounter. | Patient safety; to be confirmed | PHA-014, INT-04, DAT-04 |
| LAB-01 | Confirmed | Admin or Doctor orders an active panel for an encounter; priority Routine, Urgent or Stat. | LabOrderService, form | LAB-001, E2E-06, NEG-13, INT-03 |
| LAB-02 | Confirmed | Order states: Ordered, Collected, Processing, Resulted, Cancelled. A resulted order cannot be cancelled. | LabOrderStatus, LabOrderService | ROL-LAB-01, LAB-002, LAB-009, E2E-06, DAT-11 |
| LAB-03 | Confirmed | Admin or LabTechnician enters results with analyte, value, unit, range and flag. | LabOrdersController | ROL-LAB-01, LAB-002, E2E-01, E2E-06 |
| LAB-04 | Assumed | A result needs a collected sample, and results already entered are protected from a step back. | Normal practice; to be confirmed | LAB-005 |
| LAB-05 | Recommended | A sample can be rejected with a reason and collected again; labels identify the sample. | Not in the system | LAB-008 |
| LAB-06 | Recommended | A result is corrected as an amendment that keeps the first value. | Not in the system; only another result can be added | LAB-006 |
| LAB-07 | Recommended | Critical values notify the ordering doctor, who confirms receipt. | Not in the system; HH and LL are only shown | LAB-007 |
| IMG-01 | Confirmed | Admin or Doctor requests imaging (XRay, CT, MRI, Ultrasound, PET); the Radiologist moves it through Scheduled and Acquired. | ImagingRequestsController | ROL-RAD-01, IMG-001, IMG-002, NEG-13, INT-05 |
| IMG-02 | Confirmed | There is one report per request; the request becomes Reported and cannot be cancelled then. | ImagingService, unique index | ROL-RAD-01, IMG-002, IMG-004, DAT-11 |
| IMG-03 | Assumed | Only real status values in the right order are accepted, and Reported only comes from a report. | Normal practice; to be confirmed | IMG-003 |
| IMG-04 | Recommended | Image files, amendments and critical-finding alerts. | Not in the system | IMG-006 |
| RES-01 | Confirmed | A doctor sees unreviewed lab and imaging results and marks each as reviewed once; a new lab result needs review again. | ResultReviewService | ROL-DOC-01, LAB-003, LAB-004, IMG-005, E2E-06, INT-03, INT-05 |
| RES-02 | Confirmed | The LabTechnician sees only lab results and the Radiologist only imaging results. | ResultsController | ROL-LAB-01, ROL-RAD-01 |
| PHA-01 | Confirmed | Admin or Doctor prescribes a medication for an encounter with dose, frequency, days and instructions. | PrescriptionService | ROL-NUR-03, PHA-001, PHA-014, E2E-07, INT-04 |
| PHA-02 | Confirmed | A prescription is dispensed once by Admin or Pharmacist; stock falls by the quantity, earliest expiry first. | PrescriptionService, StockService | ROL-PHA-01, PHA-002, PHA-006, PHA-007, E2E-01, E2E-07, NEG-05, INT-07 |
| PHA-03 | Confirmed | Expired batches are never dispensed. | StockService | PHA-004 |
| PHA-04 | Confirmed | Dispensing more than recorded needs a reason and leaves a shortage to resolve. | StockShortages | PHA-005, INV-008, E2E-07 |
| PHA-05 | Confirmed | A dispensed prescription cannot be cancelled or dispensed again. | PrescriptionService | PHA-003, PHA-008 |
| PHA-06 | Recommended | Allergy and interaction warnings when prescribing and dispensing. | Not in the system; allergies are only shown | PHA-011 |
| PHA-07 | Recommended | Partial dispensing, substitution and return of medication. | Not in the system | PHA-009, PHA-010 |
| PHA-08 | Recommended | A controlled-drug register with a second signature and balance check. | Not in the system; only a flag on the medication | PHA-012 |
| BIL-01 | Confirmed | An invoice starts as Draft, gets lines from active charge items, and is issued with at least one line and a total not below zero. | InvoiceService | ROL-ACC-01, BIL-001, BIL-002, BIL-010 |
| BIL-02 | Confirmed | Only drafts are edited; only issued invoices take payments; the state follows the amount paid. | InvoiceService | ROL-DOC-03, BIL-003, INT-11, DAT-09 |
| BIL-03 | Confirmed | A payment is above zero, has at most two decimals, does not exceed the balance and uses a configured method; parallel payments cannot overpay. | InvoiceService with lock | BIL-003, BIL-004, E2E-08, E2E-10, NEG-06, DAT-06 |
| BIL-04 | Confirmed | A receipt can be opened and printed for each payment. | Receipt page | BIL-005 |
| BIL-05 | Confirmed | Consultations, lab panels, imaging, medication and nights with a set price are put on one draft invoice per visit; unpriced ones are listed for a decision. | VisitChargeService | ROL-ACC-01, ENC-003, LAB-001, BIL-007, BIL-008, BIL-011, E2E-01, E2E-02, INT-06, INT-07, INT-09 |
| BIL-06 | Confirmed | Cancelling a charged service removes the charge from a draft, or lists it for a credit note when the invoice was issued. | VisitChargeService | LAB-009, IMG-004, BIL-009, E2E-06, E2E-11, INT-08 |
| BIL-07 | Confirmed | An invoice can be voided only without payments or credits. | InvoiceService | BIL-006 |
| BIL-08 | Recommended | Large discounts and waivers need approval; deposits can be taken before an invoice. | Not in the system | BIL-012 |
| FIN-01 | Confirmed | Refunds and reversals are requested, approved or declined, then returned; payments themselves are never changed. | RefundService, append-only triggers | FIN-001, FIN-003, FIN-004, FIN-005, E2E-11, NEG-15, INT-12, DAT-09, DAT-12 |
| FIN-02 | Confirmed | By default only Admins approve, nobody approves their own request, and the person who took the cash does not return it. | FinancePolicy | ROL-ADM-02, FIN-001, FIN-002, FIN-011, NEG-14 |
| FIN-03 | Confirmed | A credit note lowers an issued invoice line by line, at most to its remaining amount. | CreditNoteService | FIN-006, E2E-11 |
| FIN-04 | Confirmed | A cashier has one open shift; a difference at closing needs an explanation; someone else reviews it. | CashierShiftService | ROL-ACC-01, FIN-007, FIN-008, INT-12 |
| FIN-05 | Confirmed | Finance reports cover up to a year and agree with payments, refunds and credit notes; a check finds disagreements. | FinanceReportService | ROL-ACC-02, FIN-009, FIN-010, REP-003, INT-12 |
| INS-01 | Confirmed | Accounts records policies per patient, one of them primary, for an active insurer. | InsuranceService | INS-001, INS-005, E2E-08 |
| INS-02 | Confirmed | A claim is filed for an issued invoice with an active policy of the same patient and an insurer number. | InsuranceService | ROL-ACC-02, INS-002, INS-004, E2E-08, INT-11 |
| INS-03 | Confirmed | Approved and Paid need an amount; Rejected needs a reason. | InsuranceService | INS-002, INS-003, E2E-08 |
| INS-04 | Assumed | Claims follow a sensible order, do not exceed the invoice, and expired policies are refused. | Normal practice; to be confirmed | INS-004 |
| INS-05 | Recommended | Eligibility checks, pre-authorisation, co-payment, benefit limits and electronic claims. | Not in the system | INS-006 |
| WRD-01 | Confirmed | Admins create wards and beds (type Standard, Isolation, Monitored, ICU); a bed number is unique in its ward. | WardsController, unique index | WRD-001 |
| WRD-02 | Confirmed | Bed statuses are Available, Occupied, Reserved, Cleaning, OutOfService; Occupied is only set by admitting. | BedService | WRD-002, WRD-003 |
| WRD-03 | Recommended | A bed is reserved for a named patient; isolation rules warn at admission. | Not in the system; Reserved has no patient | WRD-005 |
| WRD-04 | Assumed | A ward with patients cannot be deactivated, and beds in an inactive ward cannot be used. | Normal practice; to be confirmed | WRD-004 |
| INP-01 | Confirmed | Admin, Doctor or Nurse admits a patient to an available bed with a reason and a doctor in charge; one current stay per patient, one patient per bed. | InpatientService, unique indexes | INP-001, INP-002, E2E-03, E2E-04, E2E-12, NEG-03, NEG-21, DAT-06 |
| INP-02 | Confirmed | A transfer moves the patient to an available bed and sets the old bed to Cleaning. | InpatientService | ROL-NUR-02, INP-004, E2E-05 |
| INP-03 | Confirmed | Doctors write ward rounds and nurses nursing notes, which cannot be edited. | InpatientService | ROL-ADM-04, ROL-DOC-02, INP-003, E2E-04 |
| INP-04 | Confirmed | Medication times are planned; each dose is recorded once as Given, Refused or Withheld, and an error is marked as wrong, not deleted. | MedicationChartService | ROL-NUR-02, INP-005, INP-006, E2E-04, NEG-07 |
| INP-05 | Confirmed | Discharge needs a doctor's complete, approved summary before Admin or Nurse records that the patient left; the approval can be withdrawn until then. | InpatientService | ROL-ADM-04, ROL-DOC-02, INP-007, INP-008, INP-009, E2E-10, NEG-20 |
| INP-06 | Confirmed | Approval charges the nights by ward type; leaving closes the encounter and sets the bed to Cleaning. | InpatientService, VisitChargeService | INP-007, INP-008, INP-009, INP-012, E2E-05, E2E-10, INT-09 |
| INP-07 | Assumed | Pending results, undispensed medication and unpaid bills are shown before discharge. | Bill and results are on the stay page | INP-011 |
| INP-08 | Recommended | Admission request and approval, transfer acceptance by the receiving ward, diet and nursing care plan. | Not in the system | INP-013 |
| THR-01 | Recommended | Surgical booking, theatre schedule, team, consent, checklist, anaesthetic record, operation note and theatre charges. | Not in the system. OperatingTheatre is only a room type | THR-001, THR-002, E2E-09 |
| INV-01 | Confirmed | Admin and Pharmacist manage categories and stock items with a unique code and reorder level. | InventoryController | INV-001, INV-007 |
| INV-02 | Confirmed | Stock in, stock out and adjustments are transactions with batch and expiry; stock is never below zero. | StockService, check constraint | INV-002, INV-003, INV-004, INV-005, NEG-08, NEG-25, INT-07, INT-10, DAT-15 |
| INV-03 | Confirmed | Items at or below reorder level, expiring batches and open shortages are listed. | /inventory/checks, analytics | ROL-PHA-01, INV-006, REP-005 |
| INV-04 | Recommended | Requisitions, transfers between stores, scheduled counts and stock valuation. | Not in the system | INV-009 |
| PRO-01 | Confirmed | A purchase order goes from Draft to Submitted to Approved (Admin) to PartiallyReceived or Received. | PurchaseOrderService | ROL-ADM-02, ROL-PHA-01, PRO-001, PRO-003, PRO-005, E2E-07 |
| PRO-02 | Confirmed | Receiving adds stock and is capped at the quantity ordered; a received order cannot be cancelled. | PurchaseOrderService | PRO-002, NEG-16, INT-10 |
| PRO-03 | Assumed | Quantities and prices are above zero, and the requester does not approve their own order. | Normal practice; to be confirmed | PRO-004, NEG-14 |
| HR-01 | Confirmed | Admin and HRManager keep departments and one employee record per staff account, numbered EMP-nnnnn. | HrService, unique indexes | ROL-HRM-01, HR-001, HR-002, HR-006, INT-13 |
| HR-02 | Confirmed | Leave is requested by HR, approved or rejected once, and approved doctor's leave blocks the calendar. | HrService, DoctorScheduleService | ROL-HRM-01, HR-003, HR-004, E2E-14, INT-14 |
| HR-03 | Assumed | Leave does not overlap, nobody approves their own, and employee status follows the leave dates. | Normal practice; to be confirmed | HR-004, HR-005, NEG-14 |
| HR-04 | Recommended | Shifts and duty rosters for staff who are not doctors; leave balances. | Not in the system | HR-007 |
| ADM-01 | Confirmed | Admins create accounts with one of ten roles, edit profiles, change email, reset access and end sessions. | UsersController | ROL-ADM-01, ADM-001, ADM-003, ADM-004, ADM-005, E2E-15 |
| ADM-02 | Confirmed | A deactivated user is signed out at once and cannot sign in; the last active Admin cannot be deactivated. | CurrentAccountCheck, UserService | HR-006, ADM-002, INT-13, SEC-06 |
| CFG-01 | Confirmed | Admins set hospital details, logo, currency, time zone, appointment rules, finance rules and message texts, with limits and protection against stale forms. | Settings | FIN-011, CFG-001, CFG-002, CFG-003, CFG-004, CFG-005, E2E-15, DAT-14, SEC-20 |
| CFG-02 | Confirmed | Admins maintain charge items, lab panels, medications, prices, wards and insurers. | Master-data pages | ROL-ADM-01, LAB-010, PHA-013, BIL-011, E2E-15, DAT-01 |
| MSG-01 | Confirmed | Users get in-app notices for their role and can choose which; patients get emails or texts only if they agreed and the channel is configured. | NotificationService, Outbox | PAT-016, MSG-001, MSG-002, MSG-004, MSG-005, E2E-13, E2E-14, INT-15 |
| MSG-02 | Confirmed | Failed messages are retried and then listed for an Admin to retry or set aside; a repeated event does not send twice. | Outbox worker, unique index | ROL-ADM-03, MSG-002, MSG-003 |
| POR-01 | Confirmed | A person signs up, asks for the link to their record, and sees nothing until reception approves it. | PatientLinkService | POR-001, POR-002, E2E-13 |
| POR-02 | Confirmed | A linked patient sees only their own appointments, visits, prescriptions and profile. | PortalController | ROL-PAT-01, ROL-PAT-02, POR-004, POR-005, SEC-09 |
| POR-03 | Confirmed | A patient books, reschedules and cancels online within the hospital's rules. | PortalController, AppointmentRules | ROL-PAT-01, POR-003, E2E-13, INT-01 |
| POR-04 | Recommended | Lab results, imaging reports and invoices in the portal; online payment. | Not in the system | POR-006 |
| REP-01 | Confirmed | Patient, revenue, occupancy, stock and finance reports agree with the records behind them. | AnalyticsService, FinanceReportService | REP-001, REP-002, REP-003, REP-004, REP-005, DAT-13 |
| REP-02 | Confirmed | Predictions are simple rules of thumb and are shown to Admin and Doctor only. | PredictiveService | REP-006, E2E-12 |
| REP-03 | Recommended | Export to a file, clinical statistics by diagnosis, scheduled reports. | Not in the system; pages can be printed | REP-007, SEC-21 |
| QUA-01 | Confirmed | Clinical staff report incidents and patient feedback (rating 1 to 5) and follow incidents to Resolved and Closed. | QualityService | QUA-001, QUA-002, QUA-003 |
| FAC-01 | Confirmed | Rooms, equipment and maintenance requests are recorded and followed. | FacilityService | THR-002, FAC-001, FAC-002 |
| DOC-01 | Confirmed | Receipts, refunds, credit notes, shift reports, lab and imaging reports, prescriptions, visit and discharge summaries print with the hospital's details. | Document pages | ENC-007, LAB-011, BIL-005, INP-010, CFG-001, SEC-21 |
| SEC-01 | Confirmed | Every page and API operation needs a signed-in user except the sign-in pages, home page and calendar feed. | RequireSession, RoleBasedAuth | SEC-01, SEC-13 |
| SEC-02 | Confirmed | Each role reaches only its own functions, by menu, address and API alike. | Role matrix, verified | ROL-DOC-03, ROL-NUR-03, ROL-REC-02, ROL-HRM-02, ROL-PAT-02, ACC-A-00, ACC-A-SCH, ACC-A-INP, ACC-A-POR, ACC-D-00, ACC-D-PAT, ACC-D-APT, ACC-D-SCH, ACC-D-LAB and 197 more (ACC cases) |
| SEC-03 | Confirmed | Passwords have at least 10 characters, do not contain the username and are stored hashed; sign-in is limited to 10 tries a minute per username. | AuthService, rate limiter | SEC-01, SEC-02, SEC-03, SEC-22 |
| SEC-04 | Confirmed | A session ends after 60 idle minutes, on sign-out, password change, deactivation or by an Admin. | SESSION settings, SessionStamp | ADM-004, NEG-18, SEC-05, SEC-06 |
| SEC-05 | Confirmed | Staff can add an authenticator app with recovery codes. | SecondFactorService | SEC-04 |
| SEC-06 | Confirmed | Forms are protected against forged requests, scripts in text are not executed, and safe headers are sent. | Antiforgery, CSP | NEG-10, NEG-19, SEC-14, SEC-15, SEC-16, SEC-17, SEC-18, NFR-20 |
| SEC-07 | Recommended | Access by department, ward or treating team, and a break-glass reason for other records. | Not in the system | SEC-11 |
| SEC-08 | Recommended | Compulsory second factor for staff, password history, limits on parallel sessions. | Not in the system | SEC-07 |
| AUD-01 | Confirmed | Creating, changing and deleting records and signing in are logged with user, time and change; only Admins read the log. | AuditInterceptor, AuditEntriesController | AUD-001, AUD-002, SEC-12, NFR-16 |
| AUD-02 | Recommended | Opening a patient record and exports are logged, and the log cannot be written by hand. | Not found in the system | AUD-002, SEC-12 |
| NFR-01 | Assumed | Pages open quickly at the volumes of the busiest day; the targets in section 12 need approval. | PERFORMANCE.md measurements | NFR-01, NFR-02, NFR-03, NFR-04, NFR-05, NFR-08 |
| NFR-02 | Assumed | The service is available during hospital hours and recovers from a failed release. | DEPLOYMENT.md rollback | DAT-16, NFR-06, NFR-07, NFR-09, NFR-15, NFR-21 |
| NFR-03 | Confirmed | Encrypted daily backups can be made, checked and restored once set up on the server. | BACKUP_AND_RECOVERY.md | ROL-ADM-03, SEC-22, NFR-10, NFR-11 |
| NFR-04 | Assumed | Pages work with keyboard, screen reader, current browsers, tablets and phones. | TESTING.md, browser tests | NFR-12, NFR-13, NFR-14 |
| NFR-05 | Recommended | Retention periods and secure deletion for medical and financial records. | Not in the system | NFR-17 |
| NFR-06 | Confirmed | Errors show a safe message and leave no half-saved record. | Error handling, transactions | NEG-09, NEG-17, NEG-23, NEG-24, DAT-03, DAT-07, NFR-18, NFR-19 |
