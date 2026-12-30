# End-to-end workflows (section 7)

[Contents](README.md)

## 7. End-to-end workflow test cases

Run each with one person for each role, in the order of the steps. The role stands before the action. Then check the points for the whole workflow, and run the unsuccessful paths and the interruption as separate passes.

<a id="e2e-01"></a>
#### E2E-01 · Normal outpatient visit, from registration to a paid invoice

| Field | |
| --- | --- |
| Module | End to end |
| Participating roles | Receptionist, Nurse, Doctor, LabTechnician, Pharmacist, AccountsManager |
| Type | End to end |
| Priority | Critical |
| Starting conditions | Standard test data (section 13) is loaded. Each role is signed in with its own account. TP-01 is not registered; qa.doctor works today; prices are set; ST-01 has at least 15. |
| Test data | TP-01; vitals of TRI-001; FBC; M-01, 15 tablets |
| Requirements | REQ-APT-04, REQ-ENC-04, REQ-LAB-03, REQ-PHA-02, REQ-BIL-05 |
| Related cases | PAT-001, LAB-001, PHA-002, BIL-007 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | [Receptionist] Register TP-01 and book qa.doctor today. | Patient and appointment exist; status Scheduled. |
| 2 | [Receptionist] Check in. | CheckedIn, queue number; the nurse sees the visit. |
| 3 | [Nurse] Take into triage, record vitals, send to the doctor. | WaitingForDoctor with vitals on the doctor's queue. |
| 4 | [Doctor] Start the visit. | InProgress; one open encounter. |
| 5 | [Doctor] Save notes and diagnosis, order FBC. | Order at the laboratory; draft with 20.00. |
| 6 | [LabTechnician] Collect and enter results. | Resulted. |
| 7 | [Doctor] Review the result and prescribe M-01. | Reviewed; the prescription is in the pharmacy queue. |
| 8 | [Pharmacist] Dispense 15. | Stock -15; draft +7.50. |
| 9 | [Doctor] Complete the visit. | Completed; encounter closed; draft +50.00. |
| 10 | [AccountsManager] Check the draft (77.50), issue it, take 77.50 cash, print the receipt. | Paid; receipt correct. |

| For the whole workflow | |
| --- | --- |
| Data passed between modules | Patient to appointment to encounter; encounter to order, prescription and diagnosis; each service to the draft; dispensing to stock. |
| Consistency to check | Timeline shows all events in order. One appointment, one encounter, one invoice. Revenue report +77.50. Stock report -15. |
| Unsuccessful paths | The patient leaves before the doctor: cancel with a reason, no consultation charge. Card refused: no payment is recorded, the invoice stays Issued. |
| Interruption and recovery | Close the doctor's browser after saving the notes, sign in again: notes and order are there, and the visit goes on without a second encounter. |
| Permission and approval checks | Reception cannot start the visit; the nurse cannot prescribe; the pharmacist cannot take payment (403 each). |
| Final system state | Appointment Completed, encounter closed, order reviewed, prescription Dispensed, invoice Paid. |

<a id="e2e-02"></a>
#### E2E-02 · Walk-in patient

| Field | |
| --- | --- |
| Module | End to end |
| Participating roles | Receptionist, Nurse, Doctor, AccountsManager |
| Type | End to end |
| Priority | Critical |
| Starting conditions | Standard test data (section 13) is loaded. Each role is signed in with its own account. TP-08 has no appointment today; three patients wait. |
| Test data | As in the steps |
| Requirements | REQ-REC-01, REQ-BIL-05 |
| Related cases | REC-002, REC-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | [Receptionist] Check in TP-08 as a walk-in for qa.doctor. | CheckedIn with the next number, although the calendar is full. |
| 2 | [Nurse] Send directly to the doctor, reason "Dressing". | WaitingForDoctor. |
| 3 | [Doctor] Treat and complete without orders. | Completed. |
| 4 | [AccountsManager] Issue the draft of 50.00 and take cash. | Paid. |

| For the whole workflow | |
| --- | --- |
| Data passed between modules | Arrival time and queue number to all boards. |
| Consistency to check | The walk-in is counted in today's appointments and shown as a walk-in. |
| Unsuccessful paths | Second walk-in to the same doctor is refused; to qa.doctor2 it is accepted with a new number. |
| Interruption and recovery | The connection drops while checking in: after a reload there is one visit or none, never two. |
| Permission and approval checks | The doctor cannot create a walk-in (403). |
| Final system state | Visit Completed, invoice Paid. |

<a id="e2e-03"></a>
#### E2E-03 · Emergency patient with unknown identity is treated and admitted

| Field | |
| --- | --- |
| Module | End to end |
| Participating roles | Receptionist, Nurse, Doctor, Radiologist, AccountsManager |
| Type | End to end |
| Priority | Critical |
| Starting conditions | Standard test data (section 13) is loaded. Each role is signed in with its own account. TP-04 arrives unconscious; I1 Available. |
| Test data | As in the steps |
| Requirements | REQ-PAT-11, REQ-REC-03, REQ-INP-01 |
| Related cases | PAT-015, REC-006 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | [Receptionist] Register TP-04 with the placeholder rule and check in as a walk-in. | On the boards within two minutes. |
| 2 | [Nurse] Record vitals BP 82/50, SpO2 88. | Both marked as low. |
| 3 | [Nurse] Send on at once and call the doctor. | WaitingForDoctor. |
| 4 | [Doctor] Start, request an urgent chest X-ray and a FBC (Stat). | Both show their priority in the departments. |
| 5 | [Radiologist] Report. | The doctor sees the report. |
| 6 | [Doctor] Admit to I1. | Stay open, bed Occupied. |
| 7 | [Receptionist] After identification, correct name, birth date and next of kin. | The same record with all care entries. |

| For the whole workflow | |
| --- | --- |
| Data passed between modules | Vitals to the doctor, orders to the departments, patient to the bed. |
| Consistency to check | Everything stays on one patient record before and after the identity is corrected. |
| Unsuccessful paths | No ICU bed is free: admission is refused; another bed or a transfer to another hospital is recorded. |
| Interruption and recovery | The system is down: the paper form is used and entered later, with the true time in the notes. |
| Permission and approval checks | The nurse cannot order imaging (403). |
| Final system state | Inpatient in I1 with the true identity. Missing priority, quick registration and critical alerts are recorded as gaps. |

<a id="e2e-04"></a>
#### E2E-04 · Inpatient admission and three days of care

| Field | |
| --- | --- |
| Module | End to end |
| Participating roles | Doctor, Nurse, Pharmacist, LabTechnician, AccountsManager |
| Type | End to end |
| Priority | Critical |
| Starting conditions | Standard test data (section 13) is loaded. Each role is signed in with its own account. TP-02's consultation is in progress; G2 Available. |
| Test data | As in the steps |
| Requirements | REQ-INP-01, REQ-INP-03, REQ-INP-04 |
| Related cases | INP-001, INP-005 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | [Doctor] Admit to G2, "Pneumonia". | Stay open; the outpatient visit can be completed on its own. |
| 2 | [Doctor] Write a ward round, prescribe M-01, order FBC. | All belong to the inpatient encounter. |
| 3 | [Pharmacist] Dispense. | Stock falls; charge on the stay's draft. |
| 4 | [Nurse] Set times and record doses for three days, one Refused with a remark. | The chart is complete; no dose is recorded twice. |
| 5 | [LabTechnician] Enter results. | Shown on the stay page after a doctor's review. |
| 6 | [Doctor] Second ward round on day 2. | Listed after the first. |

| For the whole workflow | |
| --- | --- |
| Data passed between modules | Encounter to stay; prescription to chart; orders to the stay page. |
| Consistency to check | Occupancy +1; /inpatients, ward page and report agree. Giving a dose does not change stock a second time. |
| Unsuccessful paths | The bed was taken a moment ago: refused, choose another. The patient already has a bed: refused. |
| Interruption and recovery | The nurse's session ends during the round: after signing in the recorded doses are there, the unsaved one is still due. |
| Permission and approval checks | Reception cannot admit; the pharmacist cannot open the chart (403). |
| Final system state | Admitted in G2 with a complete chart and an open draft. |

<a id="e2e-05"></a>
#### E2E-05 · Transfer from general ward to ICU and back

| Field | |
| --- | --- |
| Module | End to end |
| Participating roles | Nurse, Doctor, AccountsManager |
| Type | End to end |
| Priority | Critical |
| Starting conditions | Standard test data (section 13) is loaded. Each role is signed in with its own account. TP-05 in G1 since yesterday; I1 and G7 Available. |
| Test data | As in the steps |
| Requirements | REQ-INP-02, REQ-INP-06 |
| Related cases | INP-004, INP-012 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | [Doctor] Record worsening in the notes. | Saved. |
| 2 | [Nurse] Transfer to I1. | I1 Occupied, G1 Cleaning. |
| 3 | [Nurse] After one night, transfer to G7. | G7 Occupied, I1 Cleaning. |
| 4 | [Nurse] Set G1 and I1 to Available. | Both can be used. |
| 5 | [Doctor] Discharge a night later. | Bill: 2 × 100.00 + 1 × 400.00. |

| For the whole workflow | |
| --- | --- |
| Data passed between modules | Bed history to the nights on the bill. |
| Consistency to check | At every moment the patient has exactly one bed; prescriptions, chart and notes stay with the stay. |
| Unsuccessful paths | I1 becomes occupied by another patient in the same second: one transfer wins, the other patient stays in the old bed. |
| Interruption and recovery | Stop the API during a transfer in a test system: afterwards the patient is in the old or the new bed, never in both or none. |
| Permission and approval checks | Reception cannot transfer. No acceptance by the receiving ward exists (gap REQ-INP-08). |
| Final system state | Discharged, beds clean, bill correct. |

<a id="e2e-06"></a>
#### E2E-06 · Laboratory workflow with a cancelled and a critical test

| Field | |
| --- | --- |
| Module | End to end |
| Participating roles | Doctor, Nurse, LabTechnician, AccountsManager |
| Type | End to end |
| Priority | Critical |
| Starting conditions | Standard test data (section 13) is loaded. Each role is signed in with its own account. TP-02's visit is in progress. |
| Test data | As in the steps |
| Requirements | REQ-LAB-01, REQ-LAB-02, REQ-LAB-03, REQ-RES-01, REQ-BIL-06 |
| Related cases | LAB-002, LAB-005, LAB-007 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | [Doctor] Order FBC and GLU. | Two orders; draft 30.00. |
| 2 | [Doctor] Cancel GLU. | Cancelled; draft 20.00. |
| 3 | [Nurse] Mark the FBC sample as collected. | Collected. |
| 4 | [LabTechnician] Enter haemoglobin 5.1 with flag LL. | Resulted; LL stands out. |
| 5 | [LabTechnician] Phone the doctor as the manual rule says. | Written down; the system has no alert. |
| 6 | [Doctor] Review and act. | Reviewed with name and time. |
| 7 | [LabTechnician] Print the report. | Equals the screen. |

| For the whole workflow | |
| --- | --- |
| Data passed between modules | Order to laboratory and charge; result to the worklist, the timeline and the reports. |
| Consistency to check | Order state, worklist and patient page agree at every step. |
| Unsuccessful paths | Sample unusable: cancel and order again, one charge. Wrong value: a further result, both visible. |
| Interruption and recovery | The laboratory's network drops while saving: after a reload the result is there once or not at all. |
| Permission and approval checks | The nurse and doctor cannot enter results; the radiologist does not see laboratory results. |
| Final system state | FBC reviewed, GLU Cancelled, one charge. |

<a id="e2e-07"></a>
#### E2E-07 · Pharmacy workflow, from an empty shelf to a dispensed prescription

| Field | |
| --- | --- |
| Module | End to end |
| Participating roles | Doctor, Pharmacist, AccountsManager, Admin |
| Type | End to end |
| Priority | Critical |
| Starting conditions | Standard test data (section 13) is loaded. Each role is signed in with its own account. RX-06 for M-04; ST-04 is 0. |
| Test data | As in the steps |
| Requirements | REQ-PHA-01, REQ-PHA-02, REQ-PHA-04, REQ-PRO-01 |
| Related cases | PHA-002, PHA-005, PRO-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | [Pharmacist] Open RX-06. | Stock 0 is visible. |
| 2 | [Pharmacist] Order M-04 from SU-01 and submit. | Submitted. |
| 3 | [Admin] Approve. | Approved. |
| 4 | [Pharmacist] Receive 100 with batch and expiry. | Stock 100. |
| 5 | [Pharmacist] Dispense 2. | Dispensed; stock 98 from the new batch. |
| 6 | [AccountsManager] Check the charge. | On the draft if priced, else on the list to decide. |

| For the whole workflow | |
| --- | --- |
| Data passed between modules | Order to receipt to stock to dispensing to charge. |
| Consistency to check | Stock equals the sum of the item's transactions; low-stock list no longer shows ST-04. |
| Unsuccessful paths | Only expired stock: refused. Prescription cancelled meanwhile: dispensing refused. |
| Interruption and recovery | Two pharmacists dispense at once: one succeeds, stock falls once. |
| Permission and approval checks | The pharmacist cannot approve the order; the nurse cannot dispense. |
| Final system state | RX-06 Dispensed, order Received. |

<a id="e2e-08"></a>
#### E2E-08 · Medical-aid patient

| Field | |
| --- | --- |
| Module | End to end |
| Participating roles | Receptionist, Doctor, AccountsManager |
| Type | End to end |
| Priority | Critical |
| Starting conditions | Standard test data (section 13) is loaded. Each role is signed in with its own account. TP-06 with POL-6001. |
| Test data | As in the steps |
| Requirements | REQ-INS-01, REQ-INS-02, REQ-INS-03, REQ-BIL-03 |
| Related cases | INS-002, INS-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | [AccountsManager] Check the cover before the visit. | Primary, valid. Eligibility is checked outside the system. |
| 2 | [Doctor] Treat and complete. | Draft of 150.00 (consultation 50, X-ray 80, FBC 20). |
| 3 | [AccountsManager] Issue and file claim CLM-8. | Pending. |
| 4 | [AccountsManager] Set Submitted, then Approved 120.00. | Saved; the invoice is still unpaid. |
| 5 | [AccountsManager] When the money arrives set Paid and record 120.00, method Insurance. | Balance 30.00. |
| 6 | [AccountsManager] Take 30.00 from the patient. | Paid. |

| For the whole workflow | |
| --- | --- |
| Data passed between modules | Policy to claim, claim number to payment reference. |
| Consistency to check | Claim amount equals the insurance payment; revenue shows 120.00 Insurance and 30.00 Cash. |
| Unsuccessful paths | Rejected with a reason: correct and file again, or the patient pays all. Expired cover (TP-07): treated as self-paying. |
| Interruption and recovery | Accounts closes the page between claim and payment: the claim is Paid and the invoice still open; the daily check must find it. |
| Permission and approval checks | Reception and doctor cannot open cover or claims (403). |
| Final system state | Claim Paid, invoice Paid. |

<a id="e2e-09"></a>
#### E2E-09 · Surgical patient, as far as the system supports it

| Field | |
| --- | --- |
| Module | End to end |
| Participating roles | Doctor, Nurse, AccountsManager |
| Type | Gap |
| Priority | High |
| Starting conditions | Standard test data (section 13) is loaded. Each role is signed in with its own account. TP-05 is admitted; OT-1 exists as a room. Theatre is not a module. |
| Test data | As in the steps |
| Requirements | REQ-THR-01 |
| Related cases | THR-001, THR-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | [Doctor] Record the plan and the paper consent in a ward round. | Saved as a note. |
| 2 | [Doctor] Order FBC, prescribe pre-medication. | Normal orders. |
| 3 | [Nurse] Record doses and vitals before and after. | On chart and encounter. |
| 4 | [Doctor] Record the operation in a note. | Saved, with author and time. |
| 5 | [AccountsManager] Add the theatre charge by hand. | On the draft. |

| For the whole workflow | |
| --- | --- |
| Data passed between modules | Only through the notes and orders of the stay. |
| Consistency to check | The stay shows all of it in time order. |
| Unsuccessful paths | The operation is cancelled: a note, and no charge. |
| Interruption and recovery | As E2E-04. |
| Permission and approval checks | Nothing checks who may operate or whether the checklist was done. |
| Final system state | Still admitted. Booking, team, consent, checklist, anaesthesia and theatre stock stay on paper until Q-01 is answered. |

<a id="e2e-10"></a>
#### E2E-10 · Discharge with medication and final bill

| Field | |
| --- | --- |
| Module | End to end |
| Participating roles | Doctor, Nurse, Pharmacist, AccountsManager, Receptionist |
| Type | End to end |
| Priority | Critical |
| Starting conditions | Standard test data (section 13) is loaded. Each role is signed in with its own account. TP-05 admitted 3 nights ago; all results are in. |
| Test data | As in the steps |
| Requirements | REQ-INP-05, REQ-INP-06, REQ-BIL-03 |
| Related cases | INP-007, INP-008, INP-011 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | [Doctor] Prescribe medication to take home. | In the queue. |
| 2 | [Pharmacist] Dispense. | On the draft. |
| 3 | [Doctor] Complete the summary and approve. | DischargeApproved; 3 nights on the draft. |
| 4 | [AccountsManager] Issue and take payment. | Paid. |
| 5 | [Nurse] Record that the patient has left. | Discharged; bed Cleaning. |
| 6 | [Nurse] Hand over the printed summary; clean the bed. | Bed Available. |
| 7 | [Receptionist] Book the follow-up. | Scheduled. |

| For the whole workflow | |
| --- | --- |
| Data passed between modules | Summary to print; nights to bill; leaving to bed and encounter. |
| Consistency to check | Occupancy -1; past stays +1; no doses due; encounter closed. |
| Unsuccessful paths | Fever returns: withdraw the approval. Patient leaves against advice: that type is chosen. Patient dies: type Died, and later bookings are to be prevented (PAT-014). |
| Interruption and recovery | Accounts adds a charge after the approval: allowed on the draft; after issuing a new invoice is needed. |
| Permission and approval checks | The nurse cannot approve; the doctor cannot record leaving; the admin cannot approve in place of a doctor. |
| Final system state | Discharged, invoice Paid, bed Available. |

<a id="e2e-11"></a>
#### E2E-11 · Service paid for but not given

| Field | |
| --- | --- |
| Module | End to end |
| Participating roles | Doctor, LabTechnician, AccountsManager, Admin |
| Type | End to end |
| Priority | Critical |
| Starting conditions | Standard test data (section 13) is loaded. Each role is signed in with its own account. TP-08's invoice with FBC 20.00 and consultation 50.00 is Paid; the sample was never taken. |
| Test data | As in the steps |
| Requirements | REQ-BIL-06, REQ-FIN-01, REQ-FIN-03 |
| Related cases | BIL-009, FIN-001, FIN-006 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | [Doctor] Cancel the FBC. | Cancelled; accounts gets an entry to decide. |
| 2 | [AccountsManager] Ask for a credit note of 20.00. | Requested. |
| 3 | [Admin] Approve. | Approved; the patient has 20.00 too much paid. |
| 4 | [AccountsManager] Ask for a refund of 20.00. | Requested. |
| 5 | [Admin] Approve. | Approved; notice to the requester. |
| 6 | [AccountsManager 2] Give the money back in cash in an open shift. | Returned. |

| For the whole workflow | |
| --- | --- |
| Data passed between modules | Cancelled order to accounts; credit note to balance; refund to shift. |
| Consistency to check | Invoice 50.00 net, paid 50.00 net, balance 0.00; Collections -20.00; the check finds nothing. |
| Unsuccessful paths | Admin declines: the invoice is unchanged. The bank refund fails: the payment counts again. |
| Interruption and recovery | The approval is clicked twice: one approval, one refund. |
| Permission and approval checks | The requester cannot approve; reception cannot ask for refunds. |
| Final system state | Nothing open; all original records are still there. |

<a id="e2e-12"></a>
#### E2E-12 · Readmission within 30 days

| Field | |
| --- | --- |
| Module | End to end |
| Participating roles | Receptionist, Doctor, Nurse, Admin |
| Type | End to end |
| Priority | High |
| Starting conditions | Standard test data (section 13) is loaded. Each role is signed in with its own account. TP-14 was discharged Home 10 days ago. |
| Test data | As in the steps |
| Requirements | REQ-INP-01, REQ-REP-02 |
| Related cases | INP-008, REP-006 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | [Receptionist] Find TP-14 and check in as a walk-in. | The same record; no new patient. |
| 2 | [Doctor] Start; open the earlier stay. | Summary, diagnoses and medication are readable. |
| 3 | [Doctor] Admit to G2. | A second stay; the first is unchanged. |
| 4 | [Admin] Open Predictive, Readmission. | TP-14 has the points for a recent encounter. |

| For the whole workflow | |
| --- | --- |
| Data passed between modules | Patient history to the new encounter. |
| Consistency to check | Two stays, two inpatient encounters, two invoices. |
| Unsuccessful paths | The old bed is still Cleaning: refused. |
| Interruption and recovery | As E2E-04. |
| Permission and approval checks | As E2E-04. |
| Final system state | Admitted again with a complete history. |

<a id="e2e-13"></a>
#### E2E-13 · From portal sign-up to a finished visit

| Field | |
| --- | --- |
| Module | End to end |
| Participating roles | Patient, Receptionist, Doctor |
| Type | End to end |
| Priority | High |
| Starting conditions | Standard test data (section 13) is loaded. Each role is signed in with its own account. TP-12 exists; no account. |
| Test data | As in the steps |
| Requirements | REQ-POR-01, REQ-POR-03, REQ-MSG-01 |
| Related cases | POR-001, POR-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | [Patient] Sign up and ask for the link. | Pending; no data. |
| 2 | [Receptionist] Approve. | Linked. |
| 3 | [Patient] Book tomorrow 10:00. | Scheduled; reception sees it. |
| 4 | [Receptionist] Check in on the day. | The normal visit begins. |
| 5 | [Doctor] Prescribe and complete. | Completed. |
| 6 | [Patient] Open My Visits and My Prescriptions. | The visit and prescription are there; results and invoices are not (gap REQ-POR-04). |

| For the whole workflow | |
| --- | --- |
| Data passed between modules | Link to appointments; visit back to the portal. |
| Consistency to check | Portal and staff pages show the same times and states. |
| Unsuccessful paths | Request declined: the patient sees the reason. |
| Interruption and recovery | The slot is taken while the patient chooses: a message, new times are offered. |
| Permission and approval checks | Another patient's ids answer 404. |
| Final system state | Visit Completed and visible to the patient only. |

<a id="e2e-14"></a>
#### E2E-14 · Doctor on leave with booked patients

| Field | |
| --- | --- |
| Module | End to end |
| Participating roles | HRManager, Receptionist, Doctor, Patient |
| Type | End to end |
| Priority | High |
| Starting conditions | Standard test data (section 13) is loaded. Each role is signed in with its own account. qa.doctor has 3 appointments next Tuesday. |
| Test data | As in the steps |
| Requirements | REQ-HR-02, REQ-SCH-02, REQ-MSG-01 |
| Related cases | HR-003, SCH-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | [HRManager] Request and approve the leave. | Three affected appointments are shown. |
| 2 | [Receptionist] Open the affected list, move two to qa.doctor2 and cancel one with a reason. | List empty. |
| 3 | [Patient] Check messages and portal. | New times and the cancellation are shown. |
| 4 | [Receptionist] Book qa.doctor for the Tuesday. | Refused. |

| For the whole workflow | |
| --- | --- |
| Data passed between modules | Leave to calendar to appointments to messages. |
| Consistency to check | No active appointment is left on the day. |
| Unsuccessful paths | Leave rejected: calendar unchanged. |
| Interruption and recovery | Leave cancelled later: the day opens again; moved patients stay moved. |
| Permission and approval checks | Reception cannot approve leave (403). |
| Final system state | Leave Approved, calendar consistent. |

<a id="e2e-15"></a>
#### E2E-15 · Set up a new hospital and treat the first patient

| Field | |
| --- | --- |
| Module | End to end |
| Participating roles | Admin |
| Type | End to end |
| Priority | High |
| Starting conditions | Standard test data (section 13) is loaded. Each role is signed in with its own account. Empty test database. |
| Test data | As in the steps |
| Requirements | REQ-ADM-01, REQ-CFG-01, REQ-CFG-02 |
| Related cases | NFR-15 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Create the first Admin at /auth/register. | Signed in; the page is closed for others afterwards. |
| 2 | Enter details, time zone, currency, wards, beds, prices, panels, medications and accounts. | All saved. |
| 3 | Run E2E-01. | Passes with this data only. |

| For the whole workflow | |
| --- | --- |
| Data passed between modules | Master data to every module. |
| Consistency to check | No page fails on empty lists before the data exists. |
| Unsuccessful paths | A second visit to /auth/register without signing in is refused. |
| Interruption and recovery | Stop after half of the settings: work can go on later. |
| Permission and approval checks | No other role opens the settings. |
| Final system state | Ready for work. |
