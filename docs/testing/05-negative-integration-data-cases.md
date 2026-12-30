# Negative, integration and data cases (sections 8 to 10)

[Contents](README.md)

## 8. Negative and boundary test cases

Limits that belong to one form are tested in its module. This part holds parallel work, wrong states and failures. After each case run queries DB-05 and DB-06.

<a id="neg-01"></a>
#### NEG-01 · Eight people book the same slot at the same moment

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Receptionist |
| Type | Concurrency |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). One free slot; eight patients. |
| Test data | As in the steps |
| Requirements | REQ-APT-02 |
| Related cases | APT-002, DAT-06 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send eight POST /api/appointments at once. | Exactly one 201, seven 409. |
| 2 | Open the calendar. | One appointment. |

<a id="neg-02"></a>
#### NEG-02 · Two walk-ins at the same moment for the same patient and doctor

| Field | |
| --- | --- |
| Module | Reception |
| User role | Receptionist, Nurse |
| Type | Concurrency |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist), qa.nurse (Nurse). |
| Test data | As in the steps |
| Requirements | REQ-REC-01 |
| Related cases | REC-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send both at once. | One visit; the other is refused. |

<a id="neg-03"></a>
#### NEG-03 · Two patients for the last bed

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Doctor, Nurse |
| Type | Concurrency |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor), qa.nurse (Nurse). Only G2 is Available. |
| Test data | As in the steps |
| Requirements | REQ-INP-01 |
| Related cases | DAT-06 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send six admissions to G2 at once, each for another patient (API). | One 200, five 409. |
| 2 | Open the ward page. | G2 has one patient. |
| 3 | Open the five other patients. | No stay was opened and no encounter is left behind. |
| 4 | Run DB-05. | No rows. |

<a id="neg-04"></a>
#### NEG-04 · Double click on starting a visit and on Close Encounter

| Field | |
| --- | --- |
| Module | Encounters |
| User role | Doctor |
| Type | Concurrency |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | As in the steps |
| Requirements | REQ-ENC-01 |
| Related cases | ENC-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Double click each. | One encounter; one consultation charge; no error page. |

<a id="neg-05"></a>
#### NEG-05 · Two pharmacists dispense the same prescription

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Pharmacist |
| Type | Concurrency |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). RX-01, 15; stock 120. |
| Test data | As in the steps |
| Requirements | REQ-PHA-02 |
| Related cases | PHA-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Two pharmacists open RX-01. | Both see Active. |
| 2 | Both submit 15 at the same moment. | One succeeds; the other reads that the prescription is already Dispensed. |
| 3 | Check stock and draft invoice. | Stock 105; one charge. |

<a id="neg-06"></a>
#### NEG-06 · Parallel and repeated payments

| Field | |
| --- | --- |
| Module | Billing |
| User role | AccountsManager |
| Type | Concurrency |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). INV-B, balance 100.00. |
| Test data | As in the steps |
| Requirements | REQ-BIL-03 |
| Related cases | BIL-004, DAT-06 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send eight full payments at once. | One 200, seven 400; Paid; one receipt. |
| 2 | On another invoice double click Record. | One payment. |
| 3 | Go back in the browser and send the form again. | Refused, or clearly a second part payment; never above the balance. |

<a id="neg-07"></a>
#### NEG-07 · Nurse and doctor change the same medication plan at once

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Nurse |
| Type | Concurrency |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | As in the steps |
| Requirements | REQ-INP-04 |
| Related cases | INP-006 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Both save new times from the same page state. | The second is told that the times changed and sees the current ones. |

<a id="neg-08"></a>
#### NEG-08 · Two different prescriptions compete for the last tablets

| Field | |
| --- | --- |
| Module | Inventory |
| User role | Pharmacist |
| Type | Concurrency |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). ST-01 has 15; two prescriptions of 15. |
| Test data | As in the steps |
| Requirements | REQ-INV-02 |
| Related cases | PHA-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Dispense both at once without a reason. | One succeeds; the other names the shortage. Stock 0, never negative. |

<a id="neg-09"></a>
#### NEG-09 · Ids that do not exist or have the wrong form

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | Receptionist |
| Type | Negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | Random id; "123"; id of another kind of record |
| Requirements | REQ-NFR-06 |
| Related cases | DAT-02 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open /patients/{id}, /billing/invoices/{id} and /appointments/{id} with each. | Not found page; no server error. |
| 2 | Send an invoice and an encounter for an unknown patient (API). | 404 or 400 with a message. |

<a id="neg-10"></a>
#### NEG-10 · Special characters and long texts

| Field | |
| --- | --- |
| Module | Patients |
| User role | Receptionist |
| Type | Negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | O'Brien-Müller; 李小龙; emoji; 10,000 characters in the notes; `<script>alert(1)</script>`; `'; DROP TABLE x;--` |
| Requirements | REQ-PAT-03, REQ-SEC-06 |
| Related cases | SEC-16 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Save each as a name or note. | Names are shown exactly as typed; too long text is refused with a message; no script runs; no database error. |

<a id="neg-11"></a>
#### NEG-11 · Dates at the edges

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Receptionist |
| Type | Negative |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 29 Feb of a normal year; 31 April; midnight; the hour that is skipped or repeated when the clock changes |
| Requirements | REQ-APT-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Book each. | Impossible dates are refused; existing times are stored and shown the same. |

<a id="neg-12"></a>
#### NEG-12 · Forbidden status changes

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Doctor, Receptionist |
| Type | State transition |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor), qa.reception (Receptionist). |
| Test data | Cancelled to CheckedIn; Completed to InProgress; NoShow to InProgress; Scheduled to WaitingForDoctor; any to "Banana" |
| Requirements | REQ-APT-04 |
| Related cases | APT-009 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send each (API). | 409, or 400 for the unknown value; status and history unchanged. |

<a id="neg-13"></a>
#### NEG-13 · Duplicate requests

| Field | |
| --- | --- |
| Module | Radiology |
| User role | Doctor |
| Type | Negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). FBC is already Ordered for this visit. |
| Test data | As in the steps |
| Requirements | REQ-IMG-01, REQ-LAB-01 |
| Related cases | BIL-007 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Order FBC again. | Recommended: a warning. Record the result; both orders are charged, so the second must be cancelled. |
| 2 | Double click Request Imaging. | One request. |

<a id="neg-14"></a>
#### NEG-14 · Self-approval in every approval process

| Field | |
| --- | --- |
| Module | Finance |
| User role | AccountsManager, Admin, HRManager |
| Type | Approval |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager), qa.admin (Admin), qa.hr (HRManager). |
| Test data | As in the steps |
| Requirements | REQ-FIN-02, REQ-PRO-03, REQ-HR-03 |
| Related cases | FIN-002, PRO-004, HR-004 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | As qa.accounts request a refund and a credit note and approve them. | Refused. |
| 2 | As qa.admin do the same. | "Someone else has to approve what you asked for." |
| 3 | As qa.accounts review the own shift. | "Someone else has to review your shift." |
| 4 | As qa.admin create, submit and approve one purchase order. | Refused, unless the owner allows it in writing (Q-11). |
| 5 | As qa.hr approve the own leave. | Refused. |

<a id="neg-15"></a>
#### NEG-15 · Money paths that fail half-way

| Field | |
| --- | --- |
| Module | Finance |
| User role | AccountsManager |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). INV-B. |
| Test data | As in the steps |
| Requirements | REQ-FIN-01 |
| Related cases | FIN-004, FIN-005 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Refund more than was paid. | Refused. |
| 2 | Ask for two refunds that together exceed the payment. | The second is refused. |
| 3 | Reverse a payment that has an open refund. | Refused or in a clear order; the sums never fall below zero. |

<a id="neg-16"></a>
#### NEG-16 · The same delivery is entered twice

| Field | |
| --- | --- |
| Module | Purchasing |
| User role | Pharmacist |
| Type | Concurrency |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). PO-03, 50. |
| Test data | As in the steps |
| Requirements | REQ-PRO-02 |
| Related cases | PRO-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Two users receive 50 at once. | Stock +50, not +100; the second is told. |

<a id="neg-17"></a>
#### NEG-17 · The connection drops while a payment is saved

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | AccountsManager |
| Type | Recovery |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | As in the steps |
| Requirements | REQ-NFR-06 |
| Related cases | DAT-07 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Fill in a payment of 40.00 on INV-C; switch the network off; choose Record. | A browser or page error; nothing claims success. |
| 2 | Switch the network on and reload the invoice. | The payment is there once or not at all, and the page shows which. |
| 3 | If it is missing, record it again. | Paid once; one receipt. |
| 4 | Repeat with the network cut after the request was sent. | The same rule holds; DB-06 finds nothing. |

<a id="neg-18"></a>
#### NEG-18 · The session ends while a long note is written

| Field | |
| --- | --- |
| Module | Security |
| User role | Doctor |
| Type | Recovery |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). The idle time is set to 2 minutes in the test system. |
| Test data | As in the steps |
| Requirements | REQ-SEC-04 |
| Related cases | SEC-05 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Write for 3 minutes without saving, then save. | Sign-in page; a clear message. Record whether the text is lost (Q-13); nothing is half saved. |

<a id="neg-19"></a>
#### NEG-19 · Refresh and back after saving

| Field | |
| --- | --- |
| Module | Security |
| User role | Receptionist |
| Type | Negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | As in the steps |
| Requirements | REQ-SEC-06 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Save a patient, an appointment and a walk-in; press refresh and back after each. | No second record. |

<a id="neg-20"></a>
#### NEG-20 · Discharge out of order

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Doctor, Nurse |
| Type | Negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor), qa.nurse (Nurse). |
| Test data | As in the steps |
| Requirements | REQ-INP-05 |
| Related cases | INP-011 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Record leaving for a stay without approval. | "A doctor has to approve the discharge first." |
| 2 | As doctor approve without diagnosis. | Refused; the missing parts are named. |
| 3 | As nurse approve (API). | 403. |
| 4 | After the patient has left, transfer and write a note. | "This patient has already left the hospital." |

<a id="neg-21"></a>
#### NEG-21 · Admission entered by mistake

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Doctor |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). TP-08 was admitted instead of TP-02. |
| Test data | As in the steps |
| Requirements | REQ-INP-01 |
| Related cases | WRD-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look for a way to cancel the admission. | None exists. The way today: approve the discharge with a note, record leaving, take the night off the draft, clean the bed. Record for REQ-INP-08. |

<a id="neg-22"></a>
#### NEG-22 · Work on a record that is no longer current

| Field | |
| --- | --- |
| Module | Patients |
| User role | Receptionist, Doctor |
| Type | Negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist), qa.doctor (Doctor). |
| Test data | TP-13 (deceased); a patient deleted in another browser; a deactivated doctor |
| Requirements | REQ-PAT-10 |
| Related cases | PAT-014 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Book TP-13, who died. | Refused or warned (Q-18); record the result. |
| 2 | Delete a patient in one browser and book them in another. | A message that the record was not found; no server error. |
| 3 | Book qa.doctor3. | "Choose a doctor from the list." |

<a id="neg-23"></a>
#### NEG-23 · The database is unavailable

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | Admin |
| Type | Negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). Test system. |
| Test data | As in the steps |
| Requirements | REQ-NFR-06 |
| Related cases | DAT-07 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Stop PostgreSQL and open a page and save a form. | A readable error page without technical details; nothing half saved. |
| 2 | Start it. | Pages work again without restarting the application. |

<a id="neg-24"></a>
#### NEG-24 · The API is unavailable while the web app runs

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | Admin |
| Type | Negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-NFR-06 |
| Related cases | NFR-07 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Stop the API and use the pages. | Readable error; the user stays signed in and can go on after the start. |

<a id="neg-25"></a>
#### NEG-25 · Batch that expires today

| Field | |
| --- | --- |
| Module | Inventory |
| User role | Pharmacist |
| Type | Boundary |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). Batch with today's date as expiry. |
| Test data | As in the steps |
| Requirements | REQ-INV-02 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Dispense from it, then again the next day. | Record whether today counts as usable; the next day it is refused. The rule is the same in dispensing, issue and lists. |

## 9. Integration test cases



<a id="int-01"></a>
#### INT-01 · Portal booking and staff booking share one calendar

| Field | |
| --- | --- |
| Module | Patient portal |
| User role | Patient, Receptionist |
| Type | Integration |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient), qa.reception (Receptionist). |
| Test data | As in the steps |
| Requirements | REQ-POR-03, REQ-APT-02 |
| Related cases | POR-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Reception books 10:00 while the patient has the page open and then chooses 10:00. | The patient is refused and sees new times. |

<a id="int-02"></a>
#### INT-02 · Triage data reaches the consultation

| Field | |
| --- | --- |
| Module | Reception |
| User role | Nurse, Doctor |
| Type | Integration |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse), qa.doctor (Doctor). |
| Test data | As in the steps |
| Requirements | REQ-REC-02, REQ-TRI-01 |
| Related cases | TRI-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Compare each vital on the triage page, doctor queue, consultation and encounter summary. | Same values, units and time. |

<a id="int-03"></a>
#### INT-03 · Order and result keep patient, encounter and doctor

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | Doctor, LabTechnician |
| Type | Integration |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor), qa.lab (LabTechnician). |
| Test data | As in the steps |
| Requirements | REQ-LAB-01, REQ-RES-01 |
| Related cases | LAB-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Register two patients called Sample and check both in for qa.doctor. | Both on the queue, told apart by MRN. |
| 2 | Order FBC for both. | Two orders with the right MRN at the laboratory. |
| 3 | Enter haemoglobin 9.0 for the first and 14.0 for the second. | Saved. |
| 4 | Open each patient's page, timeline, result and report. | 9.0 only on the first, 14.0 only on the second. |

<a id="int-04"></a>
#### INT-04 · Orders and prescriptions belong to the encounter's patient

| Field | |
| --- | --- |
| Module | Encounters |
| User role | Doctor, Pharmacist |
| Type | Integration |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor), qa.pharm (Pharmacist). |
| Test data | As in the steps |
| Requirements | REQ-ENC-06, REQ-PHA-01 |
| Related cases | PHA-014 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send lab order, imaging request and prescription with an encounter of TP-02 and patient TP-08 (API). | 400 each. |

<a id="int-05"></a>
#### INT-05 · Imaging request to report to review

| Field | |
| --- | --- |
| Module | Radiology |
| User role | Doctor, Radiologist |
| Type | Integration |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor), qa.radio (Radiologist). |
| Test data | As in the steps |
| Requirements | REQ-IMG-01, REQ-RES-01 |
| Related cases | IMG-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Follow one request through all pages. | Patient page, worklist, timeline and report agree in state and time. |

<a id="int-06"></a>
#### INT-06 · Each charge source reaches the right invoice

| Field | |
| --- | --- |
| Module | Billing |
| User role | Admin, AccountsManager |
| Type | Integration |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin), qa.accounts (AccountsManager). |
| Test data | Consultation, Lab, Imaging, Medication, Accommodation |
| Requirements | REQ-BIL-05, REQ-ENC-04 |
| Related cases | BIL-007, BIL-011 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Cause one charge of each source for one patient, in one outpatient visit and one stay. | Each is on the draft of its own encounter, once, at the price of that day. |
| 2 | Repeat with the invoice already issued. | A new draft holds the later charge; the issued one is unchanged. |

<a id="int-07"></a>
#### INT-07 · Dispensing changes stock and bill together

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Pharmacist, AccountsManager |
| Type | Integration |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist), qa.accounts (AccountsManager). |
| Test data | As in the steps |
| Requirements | REQ-PHA-02, REQ-INV-02, REQ-BIL-05 |
| Related cases | PHA-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Dispense 10 while the price is missing. | Stock -10 and an entry for accounts. |
| 2 | Make the save fail (stop the database). | Neither changes. |

<a id="int-08"></a>
#### INT-08 · Cancelling reaches billing

| Field | |
| --- | --- |
| Module | Billing |
| User role | Doctor, AccountsManager |
| Type | Integration |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor), qa.accounts (AccountsManager). |
| Test data | As in the steps |
| Requirements | REQ-BIL-06 |
| Related cases | LAB-009, BIL-009 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Cancel a lab order while the invoice is a draft. | Its line is gone and the total is lower. |
| 2 | Cancel an imaging request while the invoice is a draft. | The same. |
| 3 | Issue an invoice with both kinds, then cancel both orders. | The invoice is unchanged; two entries ask for a credit note. |
| 4 | Have the credit note approved. | The entries are settled; the balance is lower. |

<a id="int-09"></a>
#### INT-09 · Bed history becomes nights on the bill

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Nurse, AccountsManager |
| Type | Integration |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse), qa.accounts (AccountsManager). |
| Test data | As in the steps |
| Requirements | REQ-INP-06, REQ-BIL-05 |
| Related cases | INP-012 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Compare the bed history of E2E-05 with the invoice. | Nights for each ward type agree. |

<a id="int-10"></a>
#### INT-10 · Receipt updates the stock

| Field | |
| --- | --- |
| Module | Purchasing |
| User role | Pharmacist, AccountsManager |
| Type | Integration |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist), qa.accounts (AccountsManager). |
| Test data | As in the steps |
| Requirements | REQ-PRO-02, REQ-INV-02 |
| Related cases | PRO-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Compare receipt, transaction, batch and stock report. | The same quantity, batch and expiry on all four. |

<a id="int-11"></a>
#### INT-11 · Claim and invoice

| Field | |
| --- | --- |
| Module | Insurance |
| User role | AccountsManager |
| Type | Integration |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | As in the steps |
| Requirements | REQ-INS-02, REQ-BIL-02 |
| Related cases | INS-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Set the claim to Paid without recording a payment. | The invoice is still open and this is visible to accounts. Confirm the rule (Q-09). |

<a id="int-12"></a>
#### INT-12 · Payment, refund, shift and report

| Field | |
| --- | --- |
| Module | Finance |
| User role | AccountsManager, Admin |
| Type | Integration |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager), qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-FIN-01, REQ-FIN-04, REQ-FIN-05 |
| Related cases | FIN-009 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open a shift and take 100.00 in cash. | Expected cash rises by 100.00. |
| 2 | Refund 30.00 in cash with approval. | Expected cash falls by 30.00. |
| 3 | Close the shift. | Received 100.00, refunded 30.00, net 70.00. |
| 4 | Open the invoice, Collections and Revenue. | 70.00 net in each. |

<a id="int-13"></a>
#### INT-13 · Staff record and account

| Field | |
| --- | --- |
| Module | Human resources |
| User role | HRManager, Admin |
| Type | Integration |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager), qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-HR-01, REQ-ADM-02 |
| Related cases | HR-006 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Terminate an employee and compare HR and Users. | Either the account is inactive, or HR sees that it is still active. |

<a id="int-14"></a>
#### INT-14 · Leave blocks every way of booking

| Field | |
| --- | --- |
| Module | Human resources |
| User role | HRManager, Receptionist, Doctor |
| Type | Integration |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager), qa.reception (Receptionist), qa.doctor (Doctor). |
| Test data | As in the steps |
| Requirements | REQ-HR-02, REQ-SCH-02, REQ-APT-03 |
| Related cases | HR-003, SCH-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Approve qa.doctor's leave for Tuesday. | Shown on the calendar. |
| 2 | As reception book the Tuesday. | Refused. |
| 3 | As patient open the free times in the portal. | None on that day. |
| 4 | As doctor book a follow-up on that day. | Refused. |
| 5 | Move an existing appointment to that day. | Refused. |

<a id="int-15"></a>
#### INT-15 · Work counts in the menu

| Field | |
| --- | --- |
| Module | Notifications |
| User role | All staff roles |
| Type | Integration |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Accounts of the roles in section 13. |
| Test data | As in the steps |
| Requirements | REQ-MSG-01, REQ-REC-02 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | For each role compare the number in the menu with its list (visits to triage, waiting patients, results, prescriptions, shortages, drafts, unbilled, approvals, shifts, links, leave, failed messages). | Equal; they fall when the work is done. |

<a id="int-16"></a>
#### INT-16 · External services

| Field | |
| --- | --- |
| Module | Doctor schedules |
| User role | Admin |
| Type | Integration |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). Test accounts for mail and text messages; an external calendar program. |
| Test data | As in the steps |
| Requirements | REQ-SCH-03, REQ-APT-06 |
| Related cases | SCH-005 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send one message through each configured channel, and subscribe to a calendar feed. | Delivered; the feed follows a moved appointment at the next refresh. |
| 2 | Take away the configuration of one channel. | The system works; the settings page says that the channel is off. |

## 10. Data integrity test cases

The queries are in [queries.sql](queries.sql). Run them on a test copy with a read-only user. SQL that changes rows (DAT-01, DAT-05, DAT-12) only ever runs on a copy.

<a id="dat-01"></a>
#### DAT-01 · Unique values are protected in the database

| Field | |
| --- | --- |
| Module | Patients |
| User role | QA with database access |
| Type | Database |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | MRN, username, invoice number, order number, claim number, item code, charge code, panel code, bed number in ward, room number, equipment code, department name |
| Requirements | REQ-PAT-02, REQ-CFG-02 |
| Related cases | PAT-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | In a test copy, insert a second row for each with SQL. | The database refuses each. |
| 2 | Create each duplicate through the pages. | A readable message, never a server error. |
| 3 | Run query DB-01. | No rows. |

<a id="dat-02"></a>
#### DAT-02 · No impossible values are stored

| Field | |
| --- | --- |
| Module | Patients |
| User role | QA with database access |
| Type | Database |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-PAT-03 |
| Related cases | PAT-005 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Run DB-02 (blank names, future birth dates, negative prices, quantities, salaries). | No rows. |

<a id="dat-03"></a>
#### DAT-03 · No orphans

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | QA with database access |
| Type | Database |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-NFR-06 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Run DB-03 over all child tables. | No child without its parent. |

<a id="dat-04"></a>
#### DAT-04 · Patient is the same through the whole chain

| Field | |
| --- | --- |
| Module | Encounters |
| User role | QA with database access |
| Type | Database |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-ENC-06 |
| Related cases | INT-04 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Run DB-04: patient of orders, imaging, prescriptions, invoices and stays against the encounter; encounter against the appointment. | No rows. |

<a id="dat-05"></a>
#### DAT-05 · Deleting is restricted

| Field | |
| --- | --- |
| Module | Patients |
| User role | Admin |
| Type | Database |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-PAT-06 |
| Related cases | PAT-012, INS-005 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Delete a patient with an appointment through the page. | A message; nothing deleted. |
| 2 | Remove a policy that has a claim. | A message; nothing deleted. |
| 3 | In a test copy, delete the same patient with SQL. | Refused by the foreign key. |
| 4 | In the copy, delete a user who recorded a payment. | Refused. |
| 5 | Count the rows of the related tables. | As before. |

<a id="dat-06"></a>
#### DAT-06 · Results of the parallel tests

| Field | |
| --- | --- |
| Module | Appointments |
| User role | QA with database access |
| Type | Database |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-APT-02, REQ-INP-01, REQ-BIL-03 |
| Related cases | NEG-01, NEG-03, NEG-06 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | After NEG-01 to NEG-08 run DB-05: overlapping active appointments, two active allocations for a bed or patient, payments above the total, two open encounters for an appointment, negative stock. | No rows. |

<a id="dat-07"></a>
#### DAT-07 · A failed save leaves nothing behind

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | QA with database access |
| Type | Database |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-NFR-06 |
| Related cases | NEG-17, NEG-23 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Stop the database in the moment of dispensing. | After the restart the prescription is Active with old stock, or Dispensed with new stock and charge. |
| 2 | Repeat during an admission and a transfer. | One bed for each patient; encounter and stay both exist or neither. |
| 3 | Repeat during a payment. | Payment and paid amount agree. |
| 4 | Repeat during a goods receipt. | Receipt, stock and order state agree. |
| 5 | Run DB-01 to DB-10. | No rows, except the figures of DB-09. |

<a id="dat-08"></a>
#### DAT-08 · Two people save the same record

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Receptionist, Doctor |
| Type | Data integrity |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist), qa.doctor (Doctor). |
| Test data | Appointment, encounter notes, discharge summary, stock item, settings |
| Requirements | REQ-APT-08 |
| Related cases | PAT-008 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open an appointment twice, save a change in each. | The second is told that the record changed. |
| 2 | The same with a discharge summary. | "Someone else changed the summary in the meantime." |
| 3 | The same with settings. | "Someone else changed the … in the meantime." |
| 4 | The same with encounter notes and a stock item. | A warning, or a confirmed rule that the last save wins. |

<a id="dat-09"></a>
#### DAT-09 · Invoice amounts equal their parts

| Field | |
| --- | --- |
| Module | Billing |
| User role | QA with database access |
| Type | Database |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-BIL-02, REQ-FIN-01 |
| Related cases | FIN-009 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Run DB-06: total = lines - discount + tax; paid = payments less refunds and reversals; state fits the balance. | No rows. |

<a id="dat-10"></a>
#### DAT-10 · Closed encounters did not change afterwards

| Field | |
| --- | --- |
| Module | Encounters |
| User role | QA with database access |
| Type | Database |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-ENC-03 |
| Related cases | ENC-004 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Run DB-07: diagnoses, orders and prescriptions dated after the closing time. | Only cases allowed by a written rule. |

<a id="dat-11"></a>
#### DAT-11 · State and content agree

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | QA with database access |
| Type | Database |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-LAB-02, REQ-IMG-02 |
| Related cases | LAB-005, IMG-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Run DB-08: Resulted without results, results on Ordered or Cancelled orders, Reported without a report, Dispensed without a time, occupied beds without a stay. | No rows. |

<a id="dat-12"></a>
#### DAT-12 · Money records cannot be changed

| Field | |
| --- | --- |
| Module | Finance |
| User role | QA with database access |
| Type | Database |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-FIN-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | In a test copy, change the amount of a payment with SQL. | Refused by the database. |
| 2 | Delete a payment. | Refused. |
| 3 | Change and delete a payment adjustment and a credit-note line. | Refused. |
| 4 | Look for such functions in the pages. | None. |

<a id="dat-13"></a>
#### DAT-13 · Reports equal the database

| Field | |
| --- | --- |
| Module | Reports |
| User role | QA with database access |
| Type | Database |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-REP-01 |
| Related cases | REP-001, REP-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Compare each report with its query in DB-09. | Equal for a day, a month and a year. |

<a id="dat-14"></a>
#### DAT-14 · Times are stored in UTC and shown in the hospital's zone

| Field | |
| --- | --- |
| Module | Configuration |
| User role | QA with database access |
| Type | Database |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-CFG-01 |
| Related cases | CFG-004 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Save an appointment at 09:00 local time and read the row. | The stored time is 09:00 less the offset; every page and print shows 09:00. |

<a id="dat-15"></a>
#### DAT-15 · Stock equals its history

| Field | |
| --- | --- |
| Module | Inventory |
| User role | QA with database access |
| Type | Database |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-INV-02 |
| Related cases | PRO-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Run DB-10: stock of each item = sum of its transactions; sum of batches is not above the stock. | No rows. |

<a id="dat-16"></a>
#### DAT-16 · Migration of an existing database

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | Admin |
| Type | Database |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). A copy of the previous release's schema with invented data. |
| Test data | As in the steps |
| Requirements | REQ-NFR-02 |
| Related cases | NFR-15 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Start the new release on it. | Migrations finish; the row counts of all tables are the same or explained; DB-01 to DB-10 give the same results as before. |
