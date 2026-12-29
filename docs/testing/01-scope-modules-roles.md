# Scope, modules and roles (sections 1 to 4)

[Contents](README.md)

## 1. Executive summary

This plan tests the Hospital Management System (HMS) as the hospital uses it: a patient passes through reception, triage, the doctor, laboratory, imaging, pharmacy, ward and accounts, and every department must see the same truth.

- **530 test cases** cover 27 functional areas, all ten roles in the system and 15 end-to-end workflows. 233 cases are Critical.
- **130 requirements** were taken from the running application, its source code, its database and its guides. 91 are confirmed, 13 are assumed from normal practice, and 26 are recommended functions that the system does not have.
- **The access rules were measured, not only read:** 334 API operations (all but sign-in) and 86 pages were requested as each role. Section 4 and the access cases in section 5 come from that.
- **Large areas from the test request are not in the system**: theatre, electronic medical-aid claims and eligibility, partial dispensing, sample rejection, patient merging and duty rosters. They have *gap* cases that confirm the absence and the manual rule used instead. No case pretends that they exist.

**What must pass before production:** the go-live list in section 17, which holds every end-to-end workflow and the cases for patient identity, medication, money, access and restore.

**State of the plan:** all cases are *Not Run*. The existing automated suite passed when the plan was prepared (768 passed, 1 skipped, 0 failed). This is not a run of this catalogue. Findings made while preparing the plan went to the system owner separately, because this repository is public.

## 2. System scope and assumptions

### What was examined

| Source | Used for |
| --- | --- |
| Source code of the web app, API, business and data layers | Rules, states, messages, limits, roles |
| Database schema (PostgreSQL 16) with constraints and triggers | Data integrity cases, queries |
| README, SECURITY, DEPLOYMENT, BACKUP_AND_RECOVERY, PERFORMANCE, TESTING and the roadmap | Operation, recovery, targets |
| The running application with invented data | Access matrix, messages, checks of rules |

There is no user manual and no signed requirements document. The requirements in section 14 are therefore derived and need the hospital's approval.

### In scope

Web application, patient portal, API, database, printed documents, in-app notices, email and text queue, calendar feed, deployment, backup and restore.

### Out of scope

Medical devices, laboratory analysers, image archives, payment providers and insurers' systems. The HMS has no connection to them.

### Classes of functionality

| Class | Meaning | How it is tested |
| --- | --- | --- |
| **Confirmed** | Found in the code and, where possible, seen in the running system | Normal cases; a difference is a defect |
| **Assumed** | Not written down and possibly not enforced, but normal in a hospital | Cases state the expected rule. The owner confirms it before a failure becomes a defect |
| **Recommended** | Requested or common in hospitals, but not in the system | Gap cases only. They become change requests when wanted |

### Assumptions

1. Tests run on a separate test system. **Never test on the live system:** cases create, void and delete records, and every push to `main` is deployed there.
2. One hospital, one currency and one time zone. The database stores times in UTC.
3. Test mail and text-message accounts are available, and never send to real people.
4. The standard test data of section 13 is loaded before each cycle.
5. An API step uses the token of the role named in the case. Section 4 gives the addresses.

## 3. System modules and functional areas

| Module | Prefix | Functions in the system | Main pages | Works together with |
| --- | --- | --- | --- | --- |
| Patients | PAT | Registration, search, details, timeline, contact choices | /patients | All |
| Appointments | APT | Booking, calendar, reschedule, cancel, no-show, history | /appointments | Schedules, reception, portal |
| Doctor schedules | SCH | Weekly hours, slots, date changes, calendar feed | /schedules | Appointments, HR leave |
| Reception | REC | Check-in, walk-in, queue numbers, visit boards | /reception | Triage, doctor queue |
| Triage | TRI | Vitals before the consultation, age-based marks | /triage | Reception, encounters |
| Encounters | ENC | Notes, diagnoses, vitals, visit summary | /doctor-queue, /encounters | Orders, pharmacy, billing |
| Laboratory | LAB | Panels, orders, collection, results, report | /lab/orders, /lab/panels | Results, billing |
| Radiology | IMG | Requests, status, report | /imaging | Results, billing |
| Results | RES | Work list and one review by a doctor | /results | Laboratory, radiology |
| Pharmacy | PHA | Medications, prescriptions, dispensing, shortages | /prescriptions, /medications | Inventory, billing, ward |
| Billing | BIL | Prices, invoices, automatic charges, payments, receipts | /billing | All services |
| Finance | FIN | Refunds, reversals, credit notes, shifts, reports, rules | /finance | Billing |
| Insurance | INS | Insurers, cover, claims recorded by hand | /insurance | Billing |
| Wards and beds | WRD | Wards, beds, bed status | /beds/wards | Inpatients |
| Inpatients | INP | Admission, transfer, notes, medication chart, discharge | /inpatients | Beds, pharmacy, billing |
| Theatre | THR | **Not in the system** (one room type only) | – | – |
| Inventory | INV | Items, batches, stock in and out, adjustment, checks | /inventory | Pharmacy, purchasing |
| Purchasing | PRO | Suppliers, orders, approval, receipts | /supply-chain | Inventory |
| Human resources | HR | Departments, employees, leave | /hr | Accounts, schedules |
| Administration | ADM | Accounts, activation, sessions | /users | All |
| Configuration | CFG | Hospital details, rules, prices, texts | /settings | All |
| Notifications | MSG | In-app notices, email and text queue | /notifications, /messages | Appointments, finance, stock |
| Patient portal | POR | Sign-up, link to the record, own appointments and prescriptions | /portal | Appointments, reception |
| Reports | REP | Dashboard, patients, revenue, occupancy, stock, predictions | /reports, /predictive | All |
| Quality | QUA | Incidents and patient feedback | /quality | – |
| Facilities | FAC | Rooms, equipment, maintenance | /facilities | – |
| Audit | AUD | Log of changes and sign-ins | /audit | All |

### States and transitions

**Appointment** (roles: A Admin, D Doctor, N Nurse, R Receptionist; * a reason is needed)

| From | To | Roles | From | To | Roles |
| --- | --- | --- | --- | --- | --- |
| Scheduled | Confirmed | A, R, D | InTriage | InProgress * | A, D |
| Scheduled, Confirmed | CheckedIn | A, R, N | InTriage | CheckedIn * | A, N |
| CheckedIn | InTriage | A, N | WaitingForDoctor | InTriage * | A, N |
| CheckedIn | WaitingForDoctor * | A, N | Scheduled, Confirmed, CheckedIn | InProgress | A, D |
| InTriage | WaitingForDoctor | A, N | Scheduled, Confirmed | Completed | A, D |
| WaitingForDoctor | InProgress | A, D | Scheduled, Confirmed | NoShow | A, R, D |
| InProgress | Completed | A, D | NoShow, CheckedIn | Scheduled * | A, R |
| All before InProgress | Cancelled * | A, R, D | Completed, Cancelled | – | nobody |

| Record | States |
| --- | --- |
| Lab order | Ordered → Collected → Processing → Resulted; Cancelled before results |
| Imaging request | Requested → Scheduled → Acquired → Reported; Cancelled before the report |
| Prescription | Active → Dispensed, Cancelled or Expired |
| Invoice | Draft → Issued → PartiallyPaid → Paid; Overdue; Credited; Voided |
| Refund, reversal | Requested → Approved → Returned or Failed; Declined; Withdrawn |
| Credit note | Requested → Approved, Declined or Withdrawn |
| Cashier shift | Open → Closed → Reviewed |
| Claim | Pending → Submitted → Approved or Rejected → Paid |
| Admission | Admitted → DischargeApproved → Discharged |
| Bed | Available, Occupied, Reserved, Cleaning, OutOfService |
| Purchase order | Draft → Submitted → Approved → PartiallyReceived → Received; Cancelled |
| Leave | Pending → Approved, Rejected or Cancelled |
| Incident | Open → UnderInvestigation → Resolved → Closed |

**Patient lifecycle:** registered → booked or walk-in → checked in → triage → consultation → orders, results, prescription → visit completed → invoice and payment; or admission → care and transfers → discharge approved → left → follow-up or readmission.

**Approvals:** refunds, reversals and credit notes (Admin, or accounts up to a set amount), cashier shifts (another person), purchase orders (Admin), leave (HR or Admin), discharge (Doctor), portal links (Receptionist or Admin).

## 4. User roles and responsibilities

The system has **ten fixed roles**. An account has exactly one, and rights do not depend on department or ward.

### Roles named in the request

| Requested role | In the system | Note |
| --- | --- | --- |
| System Administrator | Admin | Full configuration |
| Hospital Administrator, Hospital Manager | **Missing** | Admin is the nearest and has more rights than such a person needs |
| Receptionist, Registration Officer | Receptionist | One role for both |
| Triage Nurse, Nurse, Ward Nurse | Nurse | One role for all |
| Doctor, Specialist | Doctor | The specialization is only a profile field |
| Laboratory Technician | LabTechnician | – |
| Radiographer, Radiologist | Radiologist | One role performs and reports |
| Pharmacist, Pharmacy Assistant | Pharmacist | No limited assistant role |
| Cashier, Billing, Finance and Insurance Officer | AccountsManager | Duties are separated by person, not by role |
| Ward Administrator | **Missing** | Nurse and Admin share the work |
| Theatre staff | **Missing** | No theatre module |
| Stores or Procurement Officer | **Missing** | Pharmacist, with Admin approval |
| HR Officer | HRManager | – |
| Records Officer | **Missing** | Receptionist or Admin |
| Department Head | **Missing** | A department can name a head, without rights |
| Security or Audit Officer | **Missing** | Only Admin reads the audit log |
| Patient | Patient | Portal only |

Question Q-02 asks the hospital whether these combined duties are acceptable.

### What each role does

**Admin.** Runs the system: accounts, settings, prices, master data. Also covers most daily work.

| | |
| --- | --- |
| Does | Everything in the staff application except the items under "may not". |
| May not | Write ward notes, record doses, write or approve a discharge summary, use a patient's portal. |
| Sees | Sees all patients, money and the audit log. |
| Approves | Refunds, reversals and credit notes; purchase orders; leave; shifts; portal links. Never an own money request. |
| Depends on | Needs a second Admin for own requests; HR for staff data. |

**Doctor.** Treats outpatients and inpatients.

| | |
| --- | --- |
| Does | Queue, consultation, orders, prescriptions, results, admission, ward rounds, discharge, own hours, booking. |
| May not | Payments, issuing invoices, dispensing, entering results, accounts, stock. |
| Sees | All patients, not only the own ones. Reads invoices. |
| Approves | Approves discharges; reviews results. |
| Depends on | Triage vitals from the Nurse; results from laboratory and radiology; dispensing by the Pharmacist. |

**Nurse.** Triage and ward care.

| | |
| --- | --- |
| Does | Triage, vitals, admission, transfer, medication round, nursing notes, recording departure, beds, ward stock issue, incidents. |
| May not | Diagnoses, orders, prescriptions, results, closing encounters, billing. |
| Sees | All patients; no prescriptions list, no billing. |
| Approves | None. |
| Depends on | Needs the doctor's orders and discharge approval. |

**Receptionist.** Front desk.

| | |
| --- | --- |
| Does | Registration, booking, check-in, walk-in, draft invoices, portal links, doctors' date changes. |
| May not | Clinical content, payments, issuing invoices. |
| Sees | Patient details and appointments; visit vitals through the appointment. |
| Approves | Portal link requests. |
| Depends on | Passes the patient to the Nurse; drafts to accounts. |

**Pharmacist.** Medication and stock.

| | |
| --- | --- |
| Does | Dispensing, stock items and batches, shortages, purchase orders, receipts. |
| May not | Prescribing, approving orders, patient pages, payments. |
| Sees | Prescriptions, not the patient record. |
| Approves | None. Orders go to the Admin. |
| Depends on | Prescription from the Doctor; approval by the Admin; charge to accounts. |

**LabTechnician.** Laboratory.

| | |
| --- | --- |
| Does | Collecting, entering results, reports. |
| May not | Ordering, cancelling, imaging, patient pages. |
| Sees | Laboratory orders and results only. |
| Approves | None. |
| Depends on | Order from the Doctor, review by the Doctor. |

**Radiologist.** Imaging, performing and reporting.

| | |
| --- | --- |
| Does | Status, report, reports to print. |
| May not | Requesting, cancelling, laboratory orders, patient pages. |
| Sees | Imaging requests and results only; reads the panel list. |
| Approves | None. |
| Depends on | Request from the Doctor, review by the Doctor. |

**AccountsManager.** Billing, cashier, insurance and finance.

| | |
| --- | --- |
| Does | Invoices, payments, refunds and credit notes (asking), shifts, cover and claims, finance reports, purchase orders. |
| May not | Prices and finance rules, approving own requests, clinical records. |
| Sees | Name and MRN of patients for billing; no patient pages. |
| Approves | Other people's shifts; refunds and credits up to a set amount if the Admin allows it. |
| Depends on | Charges from all departments; approval by the Admin. |

**HRManager.** Staff records.

| | |
| --- | --- |
| Does | Departments, employees, leave. |
| May not | Accounts, patients, money, clinical data. |
| Sees | Staff records with salary. |
| Approves | Leave. |
| Depends on | Admin creates accounts; leave changes the doctors' calendar and reception's work. |

**Patient.** Uses the portal.

| | |
| --- | --- |
| Does | Own appointments, visits, prescriptions, contact details, link request. |
| May not | All staff functions, other patients, results, invoices. |
| Sees | Own record, after reception approved the link. |
| Approves | None. |
| Depends on | Receptionist approves the link. |

### Access matrix

*All* means every operation of the module, a number such as *5 of 11* means some, – means none. Measured on the API; the menu and pages have to follow the same rules. The workbook holds the full list of operations.

| Module | Admin | Doctor | Nurse | Reception | Pharmacist | Lab | Radiology | Accounts | HR | Patient |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Patients | All | 12 of 17 | 12 of 17 | 16 of 17 | – | – | – | 3 of 17 | – | – |
| Appointments and boards | All | 11 of 14 | 9 of 14 | 11 of 14 | – | – | – | – | – | – |
| Doctor schedules | 9 of 12 | 11 of 12 | 4 of 12 | 7 of 12 | – | – | – | – | – | – |
| Encounters | All | All | 9 of 13 | – | – | – | – | – | – | – |
| Laboratory | All | 7 of 11 | 6 of 11 | – | – | 7 of 11 | 2 of 11 | – | – | – |
| Radiology | All | 5 of 7 | 3 of 7 | – | – | – | 5 of 7 | – | – | – |
| Results | All | All | 1 of 2 | – | – | 1 of 2 | 1 of 2 | – | – | – |
| Pharmacy | All | 10 of 14 | 3 of 14 | – | 9 of 14 | – | – | – | – | – |
| Billing | All | 4 of 23 | – | 5 of 23 | – | – | – | 19 of 23 | – | – |
| Finance | All | – | – | – | – | – | – | 27 of 28 | – | – |
| Insurance | All | – | – | – | – | – | – | 9 of 11 | – | – |
| Wards and beds | All | 7 of 13 | 8 of 13 | 7 of 13 | – | – | – | – | – | – |
| Inpatients | 10 of 16 | 15 of 16 | 14 of 16 | – | – | – | – | – | – | – |
| Inventory | All | – | 7 of 19 | – | All | – | – | 6 of 19 | – | – |
| Purchasing | All | – | – | – | 11 of 14 | – | – | 10 of 14 | – | – |
| Human resources | All | – | – | – | – | – | – | – | All | – |
| Accounts and settings | All | – | – | – | – | – | – | – | – | – |
| Patient portal | 13 of 17 | – | – | – | – | – | – | – | – | All |
| Reports and predictions | All | 10 of 11 | – | – | – | – | – | 6 of 11 | – | – |
| Quality | All | All | All | – | – | – | – | – | – | – |
| Facilities | All | 13 of 18 | 13 of 18 | – | – | – | – | – | – | – |
| Audit | All | – | – | – | – | – | – | – | – | – |
