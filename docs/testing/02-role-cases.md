# Role-based cases (section 5)

[Contents](README.md)

## 5. Role-based test case catalogue

Each role has daily-work scenarios (ROL), one case for everything it may open, and one refused-access case for each module where it lacks rights (ACC). Functions themselves are tested in section 6; the related cases link both.

### Admin

Runs the system: accounts, settings, prices, master data. Also covers most daily work. Section 4 lists what this role may do, see and approve.

**Module and workflow cases with this role:** PAT-011, PAT-012, PAT-013, PAT-014, APT-011, APT-013, SCH-001, SCH-002, LAB-010, PHA-013, BIL-011, FIN-002, FIN-003, FIN-011, WRD-001, WRD-004, THR-001, THR-002, PRO-004, PRO-005, HR-006, ADM-001, ADM-002, ADM-003, ADM-004, ADM-005, CFG-001, CFG-002, CFG-003, CFG-004, CFG-005, MSG-001, MSG-002, MSG-003, MSG-004, MSG-005, REP-001, REP-002, REP-004, REP-005, REP-006, FAC-001, FAC-002, AUD-001, AUD-002, E2E-07, E2E-11, E2E-12, E2E-15.

<a id="rol-adm-01"></a>
#### ROL-ADM-01 · A new doctor starts

| Field | |
| --- | --- |
| Module | Administration |
| User role | Admin |
| Type | Role scenario |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-ADM-01, REQ-CFG-02 |
| Related cases | ADM-001, CFG-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Create the account, complete the profile, set weekly hours. | The doctor is offered for booking with free slots. |
| 2 | As HR add the employee record. | Linked to the account. |
| 3 | Sign in as the new doctor. | Only the doctor's menu. |

<a id="rol-adm-02"></a>
#### ROL-ADM-02 · Morning round of approvals

| Field | |
| --- | --- |
| Module | Finance |
| User role | Admin |
| Type | Role scenario |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). One refund, credit note, purchase order, leave request, closed shift and portal request wait. |
| Test data | As in the steps |
| Requirements | REQ-FIN-02, REQ-PRO-01 |
| Related cases | FIN-002, PRO-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Follow each count from the menu. | It leads to the right list. |
| 2 | Approve one, decline another with a reason. | The requesters are told; counts fall. |

<a id="rol-adm-03"></a>
#### ROL-ADM-03 · Watch the system

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | Admin |
| Type | Role scenario |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-NFR-03, REQ-MSG-02 |
| Related cases | NFR-10, MSG-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open System Status. | Version, database and backup state are shown; the age of the last backup is true. |
| 2 | Open Messages and filter on Failed. | Every failed message has its reason; Try again and Set aside are offered. |
| 3 | Open Audit Log and filter on today. | The last changes appear with user and time. |
| 4 | Open the technical checks of the API (/diagnostics/…) as Admin. | Each gives a readable answer, no server error. |

<a id="rol-adm-04"></a>
#### ROL-ADM-04 · What an Admin may not do

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Admin |
| Type | Negative permission |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-INP-03, REQ-INP-05 |
| Related cases | INP-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Try to write a ward note on TP-05's stay (API). | 403. |
| 2 | Try to record a dose. | 403. |
| 3 | Try to save and approve a discharge summary. | 403; the page offers no such button. |
| 4 | Open /portal/visits and /portal/prescriptions. | Forbidden page; no patient's portal is shown. |

<a id="acc-a-00"></a>
#### ACC-A-00 · Admin: every permitted page opens, and the menu offers no other

| Field | |
| --- | --- |
| Module | Security |
| User role | Admin |
| Type | Access, positive |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open each link of the menu. | Each page opens. The menu has no link that ends in a Forbidden page. |
| 2 | Enter these addresses: /appointments, /appointments/calendar, /appointments/create, /appointments/overlaps, /audit, /beds/wards, /beds/wards/create, /billing/automatic-charges, /billing/charge-items, /billing/invoices, /billing/invoices/create, /billing/unbilled, /doctor-queue, /doctors, /encounters, /encounters/create, /facilities/equipment, /facilities/maintenance, /facilities/rooms, /finance/cashier, /finance/credit-notes, /finance/refunds, /finance/reports, /finance/rules, /finance/shifts, /hr, /hr/departments, /hr/leave, /imaging, /imaging/create, /inpatients, /inpatients/admit, /inpatients/medication, /inpatients/past, /insurance/providers, /inventory/categories, /inventory/checks, /inventory/items, /inventory/items/create, /lab/orders, /lab/orders/create, /lab/panels, /medications, /medications/create, /messages, /nurses, /patient-links, /patients, /patients/create, /portal/doctors, /predictive, /predictive/readmission, /predictive/stock, /prescriptions, /prescriptions/create, /prescriptions/queue, /quality, /quality/feedback, /reception, /reports, /reports/inventory, /reports/occupancy, /reports/patients, /reports/revenue, /results, /schedules, /schedules/affected, /settings, /settings/messages, /supply-chain/purchase-orders, /supply-chain/purchase-orders/create, /supply-chain/suppliers, /system-status, /triage, /users. | Each opens without an error. |

<a id="acc-a-sch"></a>
#### ACC-A-SCH · Admin is refused in Doctor schedules beyond the permitted functions

| Field | |
| --- | --- |
| Module | Doctor schedules |
| User role | Admin |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | 3 of 12 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: GET /api/calendar-feed; POST /api/calendar-feed; DELETE /api/calendar-feed. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-a-inp"></a>
#### ACC-A-INP · Admin is refused in Inpatients beyond the permitted functions

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Admin |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | 6 of 16 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: POST /api/inpatients/{id}/notes; PUT /api/inpatients/{id}/summary; POST /api/inpatients/medication/doses/{doseId}/void. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-a-por"></a>
#### ACC-A-POR · Admin is refused in Patient portal beyond the permitted functions

| Field | |
| --- | --- |
| Module | Patient portal |
| User role | Admin |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | 4 of 17 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /portal, /portal/appointments, /portal/prescriptions, /portal/profile, /portal/visits. | Each shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/portal/link-request; POST /api/portal/link-request; DELETE /api/portal/link-request. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

### Doctor

Treats outpatients and inpatients. Section 4 lists what this role may do, see and approve.

**Module and workflow cases with this role:** PAT-009, PAT-010, APT-009, APT-012, SCH-004, SCH-005, ENC-001, ENC-002, ENC-003, ENC-004, ENC-006, ENC-007, ENC-008, LAB-001, LAB-003, LAB-004, LAB-009, IMG-001, IMG-004, IMG-005, PHA-001, PHA-008, PHA-011, PHA-013, PHA-014, BIL-009, INP-001, INP-003, INP-006, INP-007, INP-009, INP-010, INP-011, INP-013, THR-002, MSG-001, REP-002, REP-006, E2E-01, E2E-02, E2E-03, E2E-04, E2E-05, E2E-06, E2E-07, E2E-08, E2E-09, E2E-10, E2E-11, E2E-12, E2E-13, E2E-14.

<a id="rol-doc-01"></a>
#### ROL-DOC-01 · A clinic session with five patients

| Field | |
| --- | --- |
| Module | Encounters |
| User role | Doctor |
| Type | Role scenario |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). Five visits wait, one of them for qa.doctor2. |
| Test data | As in the steps |
| Requirements | REQ-ENC-02, REQ-RES-01 |
| Related cases | ENC-001, LAB-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open My Queue. | The four own patients in order, with vitals; the filter shows the others. |
| 2 | Treat them one after another, one with orders, one with admission, one with a follow-up. | After each the queue is right; no data of the last patient stays in the next form. |
| 3 | Review the results that came back. | Count 0 at the end. |

<a id="rol-doc-02"></a>
#### ROL-DOC-02 · Ward round over three patients

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Doctor |
| Type | Role scenario |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | As in the steps |
| Requirements | REQ-INP-03, REQ-INP-05 |
| Related cases | INP-007 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open Inpatients and filter on the own patients. | The three stays with ward, bed and days. |
| 2 | Open the first: read chart, vitals and results, then save a ward round. | The note is on this stay with name and time. |
| 3 | On the second, cancel one prescription and order another. | The old one has no further doses; the new one waits for the pharmacy. |
| 4 | On the third, complete and approve the summary. | DischargeApproved; the nurse sees the patient as leaving. |
| 5 | Return to the list. | Two Admitted, one leaving; no entry is on the wrong stay. |

<a id="rol-doc-03"></a>
#### ROL-DOC-03 · A doctor sees invoices but does not change them

| Field | |
| --- | --- |
| Module | Security |
| User role | Doctor |
| Type | Negative permission |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | As in the steps |
| Requirements | REQ-SEC-02, REQ-BIL-02 |
| Related cases | BIL-010 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open INV-B from the patient page. | Lines, payments and balance can be read; there are no buttons to change them. |
| 2 | Send PATCH /api/invoices/{id}/issue and /void. | 403; the state is unchanged. |
| 3 | Send a payment of 10.00 (POST /api/invoices/{id}/payments). | 403; nothing is recorded. |

<a id="acc-d-00"></a>
#### ACC-D-00 · Doctor: every permitted page opens, and the menu offers no other

| Field | |
| --- | --- |
| Module | Security |
| User role | Doctor |
| Type | Access, positive |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | As in the steps |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open each link of the menu. | Each page opens. The menu has no link that ends in a Forbidden page. |
| 2 | Enter these addresses: /appointments, /appointments/calendar, /appointments/create, /beds/wards, /billing/invoices, /doctor-queue, /encounters, /encounters/create, /facilities/equipment, /facilities/maintenance, /facilities/rooms, /imaging, /imaging/create, /inpatients, /inpatients/admit, /inpatients/medication, /inpatients/past, /lab/orders, /lab/orders/create, /lab/panels, /medications, /medications/create, /patients, /patients/create, /predictive, /predictive/readmission, /predictive/stock, /prescriptions, /prescriptions/create, /quality, /quality/feedback, /reports, /reports/inventory, /reports/occupancy, /reports/patients, /results, /schedules, /schedules/affected. | Each opens without an error. |

<a id="acc-d-pat"></a>
#### ACC-D-PAT · Doctor is refused in Patients beyond the permitted functions

| Field | |
| --- | --- |
| Module | Patients |
| User role | Doctor |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 5 of 17 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /patient-links. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/patient-link-requests/pending; POST /api/patient-link-requests/{id}/approve; POST /api/patient-link-requests/{id}/reject; POST /api/patient-link-requests/{id}/revoke. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-d-apt"></a>
#### ACC-D-APT · Doctor is refused in Appointments and boards beyond the permitted functions

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Doctor |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 3 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /appointments/overlaps, /reception, /triage. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/scheduling/overlaps; DELETE /api/appointments/{id}; POST /api/appointments/walk-in. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-d-sch"></a>
#### ACC-D-SCH · Doctor is refused in Doctor schedules beyond the permitted functions

| Field | |
| --- | --- |
| Module | Doctor schedules |
| User role | Doctor |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 1 of 12 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: DELETE /api/doctor-schedules/{doctorUserId}/date-changes/{id}. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-d-lab"></a>
#### ACC-D-LAB · Doctor is refused in Laboratory beyond the permitted functions

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | Doctor |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 4 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: PATCH /api/lab-orders/{id}/collect; POST /api/lab-orders/{id}/results; PATCH /api/lab-panels/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-d-img"></a>
#### ACC-D-IMG · Doctor is refused in Radiology beyond the permitted functions

| Field | |
| --- | --- |
| Module | Radiology |
| User role | Doctor |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 2 of 7 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: PATCH /api/imaging-requests/{id}/status; POST /api/imaging-requests/{id}/report. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-d-pha"></a>
#### ACC-D-PHA · Doctor is refused in Pharmacy beyond the permitted functions

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Doctor |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 4 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /prescriptions/queue. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/prescriptions/{id}/dispensing; PUT /api/medications/{id}/stock-item; PATCH /api/medications/{id}/toggle-active; PATCH /api/prescriptions/{id}/dispense. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-d-bil"></a>
#### ACC-D-BIL · Doctor is refused in Billing beyond the permitted functions

| Field | |
| --- | --- |
| Module | Billing |
| User role | Doctor |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 19 of 23 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /billing/automatic-charges, /billing/charge-items, /billing/invoices/create, /billing/unbilled. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/automatic-charges/prices/{source}; PUT /api/automatic-charges/prices/{source}; POST /api/automatic-charges/open/{id}/bill; POST /api/invoices/{id}/payments. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-d-fin"></a>
#### ACC-D-FIN · Doctor is refused in Finance

| Field | |
| --- | --- |
| Module | Finance |
| User role | Doctor |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 28 of 28 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /finance/cashier, /finance/credit-notes, /finance/refunds, /finance/reports, /finance/rules, /finance/shifts. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/finance/rules; PUT /api/finance/rules; POST /api/finance/refunds; POST /api/finance/shifts/{id}/review. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-d-ins"></a>
#### ACC-D-INS · Doctor is refused in Insurance

| Field | |
| --- | --- |
| Module | Insurance |
| User role | Doctor |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /insurance/providers. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/insurance/providers; POST /api/insurance/providers; PATCH /api/insurance/providers/{id}/toggle-active; PATCH /api/insurance/claims/{id}/status. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-d-wrd"></a>
#### ACC-D-WRD · Doctor is refused in Wards and beds beyond the permitted functions

| Field | |
| --- | --- |
| Module | Wards and beds |
| User role | Doctor |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 6 of 13 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /beds/wards/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: PATCH /api/beds/{id}/status; PATCH /api/beds/{id}/toggle-active; POST /api/wards/{wardId}/beds. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-d-inp"></a>
#### ACC-D-INP · Doctor is refused in Inpatients beyond the permitted functions

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Doctor |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 1 of 16 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: POST /api/inpatients/{id}/left. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-d-inv"></a>
#### ACC-D-INV · Doctor is refused in Inventory

| Field | |
| --- | --- |
| Module | Inventory |
| User role | Doctor |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 19 of 19 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /inventory/categories, /inventory/checks, /inventory/items, /inventory/items/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/inventory/categories; POST /api/inventory/categories; PATCH /api/inventory/categories/{id}/toggle-active; POST /api/inventory/shortages/{id}/resolve. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-d-pro"></a>
#### ACC-D-PRO · Doctor is refused in Purchasing

| Field | |
| --- | --- |
| Module | Purchasing |
| User role | Doctor |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /supply-chain/purchase-orders, /supply-chain/purchase-orders/create, /supply-chain/suppliers. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/purchase-orders; POST /api/purchase-orders; PATCH /api/purchase-orders/{id}/submit; PATCH /api/suppliers/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-d-hr"></a>
#### ACC-D-HR · Doctor is refused in Human resources

| Field | |
| --- | --- |
| Module | Human resources |
| User role | Doctor |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 15 of 15 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /hr, /hr/departments, /hr/leave. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/hr/summary; POST /api/hr/departments; POST /api/hr/departments/{id}/toggle-active; POST /api/hr/leave-requests/{id}/cancel. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-d-adm"></a>
#### ACC-D-ADM · Doctor is refused in Accounts and settings

| Field | |
| --- | --- |
| Module | Administration |
| User role | Doctor |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 30 of 30 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /doctors, /messages, /nurses, /settings, /settings/messages, /system-status, /users. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /diagnostics/database; POST /api/messages/{id}/retry; POST /api/messages/{id}/set-aside; POST /api/users/{id}/reset-password. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-d-por"></a>
#### ACC-D-POR · Doctor is refused in Patient portal

| Field | |
| --- | --- |
| Module | Patient portal |
| User role | Doctor |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 17 of 17 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /portal, /portal/appointments, /portal/doctors, /portal/prescriptions, /portal/profile, /portal/visits. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/portal/link-request; POST /api/portal/link-request; DELETE /api/portal/link-request; POST /api/portal/session. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-d-rep"></a>
#### ACC-D-REP · Doctor is refused in Reports and predictions beyond the permitted functions

| Field | |
| --- | --- |
| Module | Reports |
| User role | Doctor |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 1 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /reports/revenue. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/analytics/revenue. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-d-fac"></a>
#### ACC-D-FAC · Doctor is refused in Facilities beyond the permitted functions

| Field | |
| --- | --- |
| Module | Facilities |
| User role | Doctor |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 5 of 18 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: POST /api/facilities/rooms; PATCH /api/facilities/rooms/{id}/toggle-active; PATCH /api/facilities/maintenance-requests/{id}/close. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-d-aud"></a>
#### ACC-D-AUD · Doctor is refused in Audit

| Field | |
| --- | --- |
| Module | Audit |
| User role | Doctor |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | 4 of 4 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /audit. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/audit-entries; POST /api/audit-entries. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

### Nurse

Triage and ward care. Section 4 lists what this role may do, see and approve.

**Module and workflow cases with this role:** PAT-008, PAT-010, APT-009, REC-003, REC-006, TRI-001, TRI-002, TRI-003, TRI-004, TRI-005, ENC-005, WRD-002, WRD-003, WRD-005, INP-002, INP-003, INP-004, INP-005, INP-006, INP-008, INP-012, INV-003, QUA-001, QUA-002, QUA-003, FAC-001, E2E-01, E2E-02, E2E-03, E2E-04, E2E-05, E2E-06, E2E-09, E2E-10, E2E-12.

<a id="rol-nur-01"></a>
#### ROL-NUR-01 · Triage in a full waiting room

| Field | |
| --- | --- |
| Module | Triage |
| User role | Nurse |
| Type | Role scenario |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). Ten patients are checked in. |
| Test data | As in the steps |
| Requirements | REQ-TRI-01 |
| Related cases | TRI-001, REC-005 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open /triage. | Ten patients in order of arrival with queue numbers. |
| 2 | Take the first into triage, record vitals, send on; repeat for seven. | Each vital set is on its own patient; the waiting count falls by one each time. |
| 3 | Send the ninth on without triage, with a reason. | Accepted; the history shows the reason. |
| 4 | Send the tenth to the doctor, then back to triage with a reason and on again. | The vitals stay; the history shows each move. |
| 5 | Compare with /doctor-queue. | All ten are there, each once; the triage board is empty. |

<a id="rol-nur-02"></a>
#### ROL-NUR-02 · A ward shift

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Nurse |
| Type | Role scenario |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | As in the steps |
| Requirements | REQ-INP-04, REQ-INP-02 |
| Related cases | INP-005, INP-004 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open the medication round of W-01 and record all due doses. | The round is empty; overdue doses were marked. |
| 2 | Transfer one patient to I1. | New bed Occupied, old bed Cleaning. |
| 3 | Record that the approved patient has left. | Discharged; bed Cleaning. |
| 4 | Set a cleaned bed to Available. | It is offered for admission. |
| 5 | Issue 5 bandages (DR-01) for the ward. | Stock falls by 5 under the nurse's name. |
| 6 | Leave one dose open and let qa.nurse2 open the round. | The next nurse sees it as overdue and reads the notes. |

<a id="rol-nur-03"></a>
#### ROL-NUR-03 · Clinical limits of a nurse

| Field | |
| --- | --- |
| Module | Security |
| User role | Nurse |
| Type | Negative permission |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | As in the steps |
| Requirements | REQ-SEC-02, REQ-PHA-01 |
| Related cases | PHA-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Close an open encounter and add a diagnosis (API). | 403 each. |
| 2 | Order a lab test and an X-ray, and prescribe. | 403 each. |
| 3 | Enter a laboratory result. | 403. |
| 4 | Delete a patient without history. | The rule agreed under Q-16: refused, or allowed on purpose and logged. |

<a id="acc-n-00"></a>
#### ACC-N-00 · Nurse: every permitted page opens, and the menu offers no other

| Field | |
| --- | --- |
| Module | Security |
| User role | Nurse |
| Type | Access, positive |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | As in the steps |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open each link of the menu. | Each page opens. The menu has no link that ends in a Forbidden page. |
| 2 | Enter these addresses: /appointments, /appointments/calendar, /beds/wards, /encounters, /encounters/create, /facilities/equipment, /facilities/maintenance, /facilities/rooms, /imaging, /inpatients, /inpatients/admit, /inpatients/medication, /inpatients/past, /inventory/items, /lab/orders, /lab/panels, /medications, /patients, /patients/create, /quality, /quality/feedback, /results, /schedules, /triage. | Each opens without an error. |

<a id="acc-n-pat"></a>
#### ACC-N-PAT · Nurse is refused in Patients beyond the permitted functions

| Field | |
| --- | --- |
| Module | Patients |
| User role | Nurse |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 5 of 17 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /patient-links. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/patient-link-requests/pending; POST /api/patient-link-requests/{id}/approve; POST /api/patient-link-requests/{id}/reject; POST /api/patient-link-requests/{id}/revoke. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-apt"></a>
#### ACC-N-APT · Nurse is refused in Appointments and boards beyond the permitted functions

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Nurse |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 5 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /appointments/create, /appointments/overlaps, /doctor-queue, /reception. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/scheduling/overlaps; POST /api/appointments; PUT /api/appointments/{id}; PATCH /api/appointments/{id}/cancel. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-sch"></a>
#### ACC-N-SCH · Nurse is refused in Doctor schedules beyond the permitted functions

| Field | |
| --- | --- |
| Module | Doctor schedules |
| User role | Nurse |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 8 of 12 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /schedules/affected. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/calendar-feed; POST /api/calendar-feed; DELETE /api/calendar-feed; DELETE /api/doctor-schedules/{doctorUserId}/date-changes/{id}. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-enc"></a>
#### ACC-N-ENC · Nurse is refused in Encounters beyond the permitted functions

| Field | |
| --- | --- |
| Module | Encounters |
| User role | Nurse |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 4 of 13 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: POST /api/encounters/for-appointment/{appointmentId}; POST /api/encounters/{id}/close; DELETE /api/encounters/{id}/diagnoses/{diagnosisId}. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-lab"></a>
#### ACC-N-LAB · Nurse is refused in Laboratory beyond the permitted functions

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | Nurse |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 5 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /lab/orders/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: POST /api/lab-orders; PATCH /api/lab-orders/{id}/cancel; PATCH /api/lab-panels/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-img"></a>
#### ACC-N-IMG · Nurse is refused in Radiology beyond the permitted functions

| Field | |
| --- | --- |
| Module | Radiology |
| User role | Nurse |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 4 of 7 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /imaging/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: POST /api/imaging-requests; PATCH /api/imaging-requests/{id}/status; POST /api/imaging-requests/{id}/report. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-res"></a>
#### ACC-N-RES · Nurse is refused in Results beyond the permitted functions

| Field | |
| --- | --- |
| Module | Results |
| User role | Nurse |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 1 of 2 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: POST /api/results/{kind}/{id}/review. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-pha"></a>
#### ACC-N-PHA · Nurse is refused in Pharmacy beyond the permitted functions

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Nurse |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 11 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /medications/create, /prescriptions, /prescriptions/create, /prescriptions/queue. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/prescriptions; POST /api/medications; PUT /api/medications/{id}; PATCH /api/prescriptions/{id}/cancel. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-bil"></a>
#### ACC-N-BIL · Nurse is refused in Billing

| Field | |
| --- | --- |
| Module | Billing |
| User role | Nurse |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 23 of 23 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /billing/automatic-charges, /billing/charge-items, /billing/invoices, /billing/invoices/create, /billing/unbilled. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/automatic-charges/prices/{source}; PUT /api/automatic-charges/prices/{source}; POST /api/automatic-charges/open/{id}/bill; POST /api/invoices/{id}/payments. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-fin"></a>
#### ACC-N-FIN · Nurse is refused in Finance

| Field | |
| --- | --- |
| Module | Finance |
| User role | Nurse |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 28 of 28 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /finance/cashier, /finance/credit-notes, /finance/refunds, /finance/reports, /finance/rules, /finance/shifts. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/finance/rules; PUT /api/finance/rules; POST /api/finance/refunds; POST /api/finance/shifts/{id}/review. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-ins"></a>
#### ACC-N-INS · Nurse is refused in Insurance

| Field | |
| --- | --- |
| Module | Insurance |
| User role | Nurse |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /insurance/providers. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/insurance/providers; POST /api/insurance/providers; PATCH /api/insurance/providers/{id}/toggle-active; PATCH /api/insurance/claims/{id}/status. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-wrd"></a>
#### ACC-N-WRD · Nurse is refused in Wards and beds beyond the permitted functions

| Field | |
| --- | --- |
| Module | Wards and beds |
| User role | Nurse |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 5 of 13 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /beds/wards/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: PATCH /api/beds/{id}/toggle-active; POST /api/wards; POST /api/wards/{wardId}/beds. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-inp"></a>
#### ACC-N-INP · Nurse is refused in Inpatients beyond the permitted functions

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Nurse |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 2 of 16 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: PUT /api/inpatients/{id}/summary; POST /api/inpatients/{id}/withdraw-approval. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-inv"></a>
#### ACC-N-INV · Nurse is refused in Inventory beyond the permitted functions

| Field | |
| --- | --- |
| Module | Inventory |
| User role | Nurse |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 12 of 19 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /inventory/categories, /inventory/checks, /inventory/items/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/inventory/categories; POST /api/inventory/categories; PATCH /api/inventory/categories/{id}/toggle-active; POST /api/inventory/shortages/{id}/resolve. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-pro"></a>
#### ACC-N-PRO · Nurse is refused in Purchasing

| Field | |
| --- | --- |
| Module | Purchasing |
| User role | Nurse |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /supply-chain/purchase-orders, /supply-chain/purchase-orders/create, /supply-chain/suppliers. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/purchase-orders; POST /api/purchase-orders; PATCH /api/purchase-orders/{id}/submit; PATCH /api/suppliers/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-hr"></a>
#### ACC-N-HR · Nurse is refused in Human resources

| Field | |
| --- | --- |
| Module | Human resources |
| User role | Nurse |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 15 of 15 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /hr, /hr/departments, /hr/leave. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/hr/summary; POST /api/hr/departments; POST /api/hr/departments/{id}/toggle-active; POST /api/hr/leave-requests/{id}/cancel. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-adm"></a>
#### ACC-N-ADM · Nurse is refused in Accounts and settings

| Field | |
| --- | --- |
| Module | Administration |
| User role | Nurse |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 30 of 30 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /doctors, /messages, /nurses, /settings, /settings/messages, /system-status, /users. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /diagnostics/database; POST /api/messages/{id}/retry; POST /api/messages/{id}/set-aside; POST /api/users/{id}/reset-password. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-por"></a>
#### ACC-N-POR · Nurse is refused in Patient portal

| Field | |
| --- | --- |
| Module | Patient portal |
| User role | Nurse |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 17 of 17 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /portal, /portal/appointments, /portal/doctors, /portal/prescriptions, /portal/profile, /portal/visits. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/portal/link-request; POST /api/portal/link-request; DELETE /api/portal/link-request; POST /api/portal/session. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-rep"></a>
#### ACC-N-REP · Nurse is refused in Reports and predictions

| Field | |
| --- | --- |
| Module | Reports |
| User role | Nurse |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /predictive, /predictive/readmission, /predictive/stock, /reports, /reports/inventory, /reports/occupancy, /reports/patients, /reports/revenue. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/analytics/dashboard. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-fac"></a>
#### ACC-N-FAC · Nurse is refused in Facilities beyond the permitted functions

| Field | |
| --- | --- |
| Module | Facilities |
| User role | Nurse |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 5 of 18 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: POST /api/facilities/rooms; PATCH /api/facilities/rooms/{id}/toggle-active; PATCH /api/facilities/maintenance-requests/{id}/close. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-n-aud"></a>
#### ACC-N-AUD · Nurse is refused in Audit

| Field | |
| --- | --- |
| Module | Audit |
| User role | Nurse |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | 4 of 4 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /audit. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/audit-entries; POST /api/audit-entries. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

### Receptionist

Front desk. Section 4 lists what this role may do, see and approve.

**Module and workflow cases with this role:** PAT-001, PAT-002, PAT-003, PAT-004, PAT-005, PAT-006, PAT-007, PAT-008, PAT-010, PAT-015, PAT-016, APT-001, APT-002, APT-003, APT-004, APT-005, APT-006, APT-007, APT-008, APT-009, APT-010, SCH-003, REC-001, REC-002, REC-003, REC-004, REC-005, BIL-010, POR-001, POR-002, E2E-01, E2E-02, E2E-03, E2E-08, E2E-10, E2E-12, E2E-13, E2E-14.

<a id="rol-rec-01"></a>
#### ROL-REC-01 · One hour at the front desk

| Field | |
| --- | --- |
| Module | Patients |
| User role | Receptionist |
| Type | Role scenario |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | As in the steps |
| Requirements | REQ-PAT-01, REQ-APT-01, REQ-REC-01 |
| Related cases | PAT-001, APT-001, REC-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Register TP-01 and book today 15:00. | Patient and appointment exist. |
| 2 | Book two callers for tomorrow. | Free times are right; no overlap is possible. |
| 3 | Check in three booked patients. | Queue numbers follow each other. |
| 4 | Check in one walk-in. | Next number. |
| 5 | Cancel one appointment with a reason. | The slot is free. |
| 6 | Review and approve one portal request. | Linked to the right record. |
| 7 | Compare the boards and the count of requests in the menu. | All agree; no step needed another role. |

<a id="rol-rec-02"></a>
#### ROL-REC-02 · No clinical content at the desk

| Field | |
| --- | --- |
| Module | Security |
| User role | Receptionist |
| Type | Negative permission |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | As in the steps |
| Requirements | REQ-SEC-02, REQ-PAT-07 |
| Related cases | SEC-10 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open the page of TP-02. | Personal data, appointments and invoices only. |
| 2 | Enter the addresses of an encounter, lab order, imaging request and prescription of TP-02. | Forbidden page each. |
| 3 | Read the visit's vitals (GET /api/appointments/{id}/vitals). | Allowed today. Confirm that reception needs them (Q-04). |
| 4 | Send vitals for the visit. | 403. |

<a id="acc-rc-00"></a>
#### ACC-RC-00 · Receptionist: every permitted page opens, and the menu offers no other

| Field | |
| --- | --- |
| Module | Security |
| User role | Receptionist |
| Type | Access, positive |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | As in the steps |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open each link of the menu. | Each page opens. The menu has no link that ends in a Forbidden page. |
| 2 | Enter these addresses: /appointments, /appointments/calendar, /appointments/create, /beds/wards, /billing/invoices, /billing/invoices/create, /patient-links, /patients, /patients/create, /reception, /schedules, /schedules/affected. | Each opens without an error. |

<a id="acc-rc-pat"></a>
#### ACC-RC-PAT · Receptionist is refused in Patients beyond the permitted functions

| Field | |
| --- | --- |
| Module | Patients |
| User role | Receptionist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 1 of 17 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: POST /api/patient-link-requests/{id}/revoke. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-apt"></a>
#### ACC-RC-APT · Receptionist is refused in Appointments and boards beyond the permitted functions

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Receptionist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 3 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /appointments/overlaps, /doctor-queue, /triage. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/scheduling/overlaps; DELETE /api/appointments/{id}; POST /api/appointments/{id}/vitals. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-sch"></a>
#### ACC-RC-SCH · Receptionist is refused in Doctor schedules beyond the permitted functions

| Field | |
| --- | --- |
| Module | Doctor schedules |
| User role | Receptionist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 5 of 12 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: GET /api/calendar-feed; POST /api/calendar-feed; DELETE /api/calendar-feed; PUT /api/doctor-schedules/{doctorUserId}/schedules/{id}. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-enc"></a>
#### ACC-RC-ENC · Receptionist is refused in Encounters

| Field | |
| --- | --- |
| Module | Encounters |
| User role | Receptionist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 13 of 13 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /encounters, /encounters/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/encounters; POST /api/encounters; PUT /api/encounters/{id}; POST /api/encounters/{id}/vitals. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-lab"></a>
#### ACC-RC-LAB · Receptionist is refused in Laboratory

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | Receptionist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /lab/orders, /lab/orders/create, /lab/panels. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/lab-orders; POST /api/lab-orders; PATCH /api/lab-orders/{id}/collect; PATCH /api/lab-panels/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-img"></a>
#### ACC-RC-IMG · Receptionist is refused in Radiology

| Field | |
| --- | --- |
| Module | Radiology |
| User role | Receptionist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 7 of 7 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /imaging, /imaging/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/imaging-requests; POST /api/imaging-requests; PATCH /api/imaging-requests/{id}/status; POST /api/imaging-requests/{id}/report. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-res"></a>
#### ACC-RC-RES · Receptionist is refused in Results

| Field | |
| --- | --- |
| Module | Results |
| User role | Receptionist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 2 of 2 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /results. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/results; POST /api/results/{kind}/{id}/review. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-pha"></a>
#### ACC-RC-PHA · Receptionist is refused in Pharmacy

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Receptionist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /medications, /medications/create, /prescriptions, /prescriptions/create, /prescriptions/queue. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/medications; POST /api/medications; PUT /api/medications/{id}; PATCH /api/prescriptions/{id}/cancel. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-bil"></a>
#### ACC-RC-BIL · Receptionist is refused in Billing beyond the permitted functions

| Field | |
| --- | --- |
| Module | Billing |
| User role | Receptionist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 18 of 23 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /billing/automatic-charges, /billing/charge-items, /billing/unbilled. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/automatic-charges/prices/{source}; PUT /api/automatic-charges/prices/{source}; POST /api/automatic-charges/open/{id}/bill; POST /api/invoices/{id}/payments. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-fin"></a>
#### ACC-RC-FIN · Receptionist is refused in Finance

| Field | |
| --- | --- |
| Module | Finance |
| User role | Receptionist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 28 of 28 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /finance/cashier, /finance/credit-notes, /finance/refunds, /finance/reports, /finance/rules, /finance/shifts. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/finance/rules; PUT /api/finance/rules; POST /api/finance/refunds; POST /api/finance/shifts/{id}/review. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-ins"></a>
#### ACC-RC-INS · Receptionist is refused in Insurance

| Field | |
| --- | --- |
| Module | Insurance |
| User role | Receptionist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /insurance/providers. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/insurance/providers; POST /api/insurance/providers; PATCH /api/insurance/providers/{id}/toggle-active; PATCH /api/insurance/claims/{id}/status. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-wrd"></a>
#### ACC-RC-WRD · Receptionist is refused in Wards and beds beyond the permitted functions

| Field | |
| --- | --- |
| Module | Wards and beds |
| User role | Receptionist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 6 of 13 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /beds/wards/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: PATCH /api/beds/{id}/status; PATCH /api/beds/{id}/toggle-active; POST /api/wards/{wardId}/beds. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-inp"></a>
#### ACC-RC-INP · Receptionist is refused in Inpatients

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Receptionist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 16 of 16 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /inpatients, /inpatients/admit, /inpatients/medication, /inpatients/past. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/inpatients; POST /api/inpatients; POST /api/inpatients/register/{allocationId}; POST /api/inpatients/medication/doses/{doseId}/void. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-inv"></a>
#### ACC-RC-INV · Receptionist is refused in Inventory

| Field | |
| --- | --- |
| Module | Inventory |
| User role | Receptionist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 19 of 19 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /inventory/categories, /inventory/checks, /inventory/items, /inventory/items/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/inventory/categories; POST /api/inventory/categories; PATCH /api/inventory/categories/{id}/toggle-active; POST /api/inventory/shortages/{id}/resolve. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-pro"></a>
#### ACC-RC-PRO · Receptionist is refused in Purchasing

| Field | |
| --- | --- |
| Module | Purchasing |
| User role | Receptionist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /supply-chain/purchase-orders, /supply-chain/purchase-orders/create, /supply-chain/suppliers. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/purchase-orders; POST /api/purchase-orders; PATCH /api/purchase-orders/{id}/submit; PATCH /api/suppliers/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-hr"></a>
#### ACC-RC-HR · Receptionist is refused in Human resources

| Field | |
| --- | --- |
| Module | Human resources |
| User role | Receptionist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 15 of 15 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /hr, /hr/departments, /hr/leave. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/hr/summary; POST /api/hr/departments; POST /api/hr/departments/{id}/toggle-active; POST /api/hr/leave-requests/{id}/cancel. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-adm"></a>
#### ACC-RC-ADM · Receptionist is refused in Accounts and settings

| Field | |
| --- | --- |
| Module | Administration |
| User role | Receptionist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 30 of 30 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /doctors, /messages, /nurses, /settings, /settings/messages, /system-status, /users. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /diagnostics/database; POST /api/messages/{id}/retry; POST /api/messages/{id}/set-aside; POST /api/users/{id}/reset-password. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-por"></a>
#### ACC-RC-POR · Receptionist is refused in Patient portal

| Field | |
| --- | --- |
| Module | Patient portal |
| User role | Receptionist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 17 of 17 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /portal, /portal/appointments, /portal/doctors, /portal/prescriptions, /portal/profile, /portal/visits. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/portal/link-request; POST /api/portal/link-request; DELETE /api/portal/link-request; POST /api/portal/session. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-rep"></a>
#### ACC-RC-REP · Receptionist is refused in Reports and predictions

| Field | |
| --- | --- |
| Module | Reports |
| User role | Receptionist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /predictive, /predictive/readmission, /predictive/stock, /reports, /reports/inventory, /reports/occupancy, /reports/patients, /reports/revenue. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/analytics/dashboard. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-qua"></a>
#### ACC-RC-QUA · Receptionist is refused in Quality

| Field | |
| --- | --- |
| Module | Quality |
| User role | Receptionist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 12 of 12 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /quality, /quality/feedback. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/quality/summary; POST /api/quality/incidents; POST /api/quality/incidents/{id}/assign; POST /api/quality/feedback. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-fac"></a>
#### ACC-RC-FAC · Receptionist is refused in Facilities

| Field | |
| --- | --- |
| Module | Facilities |
| User role | Receptionist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 18 of 18 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /facilities/equipment, /facilities/maintenance, /facilities/rooms. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/facilities/rooms; POST /api/facilities/rooms; PATCH /api/facilities/rooms/{id}/toggle-active; PATCH /api/facilities/maintenance-requests/{id}/close. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-rc-aud"></a>
#### ACC-RC-AUD · Receptionist is refused in Audit

| Field | |
| --- | --- |
| Module | Audit |
| User role | Receptionist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | 4 of 4 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /audit. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/audit-entries; POST /api/audit-entries. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

### Pharmacist

Medication and stock. Section 4 lists what this role may do, see and approve.

**Module and workflow cases with this role:** PAT-009, PHA-002, PHA-003, PHA-004, PHA-005, PHA-006, PHA-007, PHA-009, PHA-010, PHA-011, PHA-012, INV-001, INV-002, INV-004, INV-005, INV-006, INV-008, INV-009, PRO-001, PRO-002, PRO-003, PRO-004, MSG-001, REP-005, E2E-01, E2E-04, E2E-07, E2E-10.

<a id="rol-pha-01"></a>
#### ROL-PHA-01 · A day in the pharmacy

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Pharmacist |
| Type | Role scenario |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | As in the steps |
| Requirements | REQ-PHA-02, REQ-INV-03, REQ-PRO-01 |
| Related cases | PHA-002, INV-006, PRO-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open the queue and dispense three prescriptions, one with a shortage and a reason. | Three Dispensed; one entry under Stock to Check. |
| 2 | Count the shelf and resolve the shortage. | Closed with explanation. |
| 3 | Issue the expired batch C1. | Waste; it is gone from the expiring list. |
| 4 | Count two items and adjust. | Adjustments with reasons. |
| 5 | Create and submit an order for ST-04; after approval receive it. | Stock rises; the item is no longer low. |
| 6 | Compare each item's stock with its transactions (DB-10). | They agree. |

<a id="acc-ph-00"></a>
#### ACC-PH-00 · Pharmacist: every permitted page opens, and the menu offers no other

| Field | |
| --- | --- |
| Module | Security |
| User role | Pharmacist |
| Type | Access, positive |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | As in the steps |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open each link of the menu. | Each page opens. The menu has no link that ends in a Forbidden page. |
| 2 | Enter these addresses: /inventory/categories, /inventory/checks, /inventory/items, /inventory/items/create, /medications, /prescriptions, /prescriptions/queue, /supply-chain/purchase-orders, /supply-chain/purchase-orders/create, /supply-chain/suppliers. | Each opens without an error. |

<a id="acc-ph-pat"></a>
#### ACC-PH-PAT · Pharmacist is refused in Patients

| Field | |
| --- | --- |
| Module | Patients |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 17 of 17 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /patient-links, /patients, /patients/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/patient-link-requests/pending; POST /api/patient-link-requests/{id}/approve; POST /api/patient-link-requests/{id}/reject; DELETE /api/patients/{id}. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-apt"></a>
#### ACC-PH-APT · Pharmacist is refused in Appointments and boards

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /appointments, /appointments/calendar, /appointments/create, /appointments/overlaps, /doctor-queue, /reception, /triage. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/appointments; POST /api/appointments; PUT /api/appointments/{id}; POST /api/appointments/{id}/vitals. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-sch"></a>
#### ACC-PH-SCH · Pharmacist is refused in Doctor schedules

| Field | |
| --- | --- |
| Module | Doctor schedules |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 12 of 12 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /schedules, /schedules/affected. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/calendar-feed; POST /api/calendar-feed; DELETE /api/calendar-feed; DELETE /api/doctor-schedules/{doctorUserId}/date-changes/{id}. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-enc"></a>
#### ACC-PH-ENC · Pharmacist is refused in Encounters

| Field | |
| --- | --- |
| Module | Encounters |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 13 of 13 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /encounters, /encounters/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/encounters; POST /api/encounters; PUT /api/encounters/{id}; POST /api/encounters/{id}/vitals. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-lab"></a>
#### ACC-PH-LAB · Pharmacist is refused in Laboratory

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /lab/orders, /lab/orders/create, /lab/panels. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/lab-orders; POST /api/lab-orders; PATCH /api/lab-orders/{id}/collect; PATCH /api/lab-panels/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-img"></a>
#### ACC-PH-IMG · Pharmacist is refused in Radiology

| Field | |
| --- | --- |
| Module | Radiology |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 7 of 7 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /imaging, /imaging/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/imaging-requests; POST /api/imaging-requests; PATCH /api/imaging-requests/{id}/status; POST /api/imaging-requests/{id}/report. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-res"></a>
#### ACC-PH-RES · Pharmacist is refused in Results

| Field | |
| --- | --- |
| Module | Results |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 2 of 2 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /results. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/results; POST /api/results/{kind}/{id}/review. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-pha"></a>
#### ACC-PH-PHA · Pharmacist is refused in Pharmacy beyond the permitted functions

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 5 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /medications/create, /prescriptions/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: POST /api/medications; PUT /api/medications/{id}; PATCH /api/prescriptions/{id}/cancel. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-bil"></a>
#### ACC-PH-BIL · Pharmacist is refused in Billing

| Field | |
| --- | --- |
| Module | Billing |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 23 of 23 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /billing/automatic-charges, /billing/charge-items, /billing/invoices, /billing/invoices/create, /billing/unbilled. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/automatic-charges/prices/{source}; PUT /api/automatic-charges/prices/{source}; POST /api/automatic-charges/open/{id}/bill; POST /api/invoices/{id}/payments. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-fin"></a>
#### ACC-PH-FIN · Pharmacist is refused in Finance

| Field | |
| --- | --- |
| Module | Finance |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 28 of 28 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /finance/cashier, /finance/credit-notes, /finance/refunds, /finance/reports, /finance/rules, /finance/shifts. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/finance/rules; PUT /api/finance/rules; POST /api/finance/refunds; POST /api/finance/shifts/{id}/review. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-ins"></a>
#### ACC-PH-INS · Pharmacist is refused in Insurance

| Field | |
| --- | --- |
| Module | Insurance |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /insurance/providers. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/insurance/providers; POST /api/insurance/providers; PATCH /api/insurance/providers/{id}/toggle-active; PATCH /api/insurance/claims/{id}/status. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-wrd"></a>
#### ACC-PH-WRD · Pharmacist is refused in Wards and beds

| Field | |
| --- | --- |
| Module | Wards and beds |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 13 of 13 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /beds/wards, /beds/wards/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/beds/{id}; PATCH /api/beds/{id}/status; PATCH /api/beds/{id}/toggle-active; POST /api/wards/{wardId}/beds. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-inp"></a>
#### ACC-PH-INP · Pharmacist is refused in Inpatients

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 16 of 16 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /inpatients, /inpatients/admit, /inpatients/medication, /inpatients/past. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/inpatients; POST /api/inpatients; POST /api/inpatients/register/{allocationId}; POST /api/inpatients/medication/doses/{doseId}/void. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-pro"></a>
#### ACC-PH-PRO · Pharmacist is refused in Purchasing beyond the permitted functions

| Field | |
| --- | --- |
| Module | Purchasing |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 3 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: PATCH /api/purchase-orders/{id}/approve; POST /api/suppliers; PATCH /api/suppliers/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-hr"></a>
#### ACC-PH-HR · Pharmacist is refused in Human resources

| Field | |
| --- | --- |
| Module | Human resources |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 15 of 15 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /hr, /hr/departments, /hr/leave. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/hr/summary; POST /api/hr/departments; POST /api/hr/departments/{id}/toggle-active; POST /api/hr/leave-requests/{id}/cancel. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-adm"></a>
#### ACC-PH-ADM · Pharmacist is refused in Accounts and settings

| Field | |
| --- | --- |
| Module | Administration |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 30 of 30 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /doctors, /messages, /nurses, /settings, /settings/messages, /system-status, /users. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /diagnostics/database; POST /api/messages/{id}/retry; POST /api/messages/{id}/set-aside; POST /api/users/{id}/reset-password. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-por"></a>
#### ACC-PH-POR · Pharmacist is refused in Patient portal

| Field | |
| --- | --- |
| Module | Patient portal |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 17 of 17 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /portal, /portal/appointments, /portal/doctors, /portal/prescriptions, /portal/profile, /portal/visits. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/portal/link-request; POST /api/portal/link-request; DELETE /api/portal/link-request; POST /api/portal/session. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-rep"></a>
#### ACC-PH-REP · Pharmacist is refused in Reports and predictions

| Field | |
| --- | --- |
| Module | Reports |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /predictive, /predictive/readmission, /predictive/stock, /reports, /reports/inventory, /reports/occupancy, /reports/patients, /reports/revenue. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/analytics/dashboard. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-qua"></a>
#### ACC-PH-QUA · Pharmacist is refused in Quality

| Field | |
| --- | --- |
| Module | Quality |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 12 of 12 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /quality, /quality/feedback. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/quality/summary; POST /api/quality/incidents; POST /api/quality/incidents/{id}/assign; POST /api/quality/feedback. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-fac"></a>
#### ACC-PH-FAC · Pharmacist is refused in Facilities

| Field | |
| --- | --- |
| Module | Facilities |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 18 of 18 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /facilities/equipment, /facilities/maintenance, /facilities/rooms. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/facilities/rooms; POST /api/facilities/rooms; PATCH /api/facilities/rooms/{id}/toggle-active; PATCH /api/facilities/maintenance-requests/{id}/close. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ph-aud"></a>
#### ACC-PH-AUD · Pharmacist is refused in Audit

| Field | |
| --- | --- |
| Module | Audit |
| User role | Pharmacist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 4 of 4 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /audit. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/audit-entries; POST /api/audit-entries. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

### LabTechnician

Laboratory. Section 4 lists what this role may do, see and approve.

**Module and workflow cases with this role:** LAB-002, LAB-004, LAB-005, LAB-006, LAB-007, LAB-008, LAB-011, E2E-01, E2E-04, E2E-06, E2E-11.

<a id="rol-lab-01"></a>
#### ROL-LAB-01 · A laboratory run

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | LabTechnician |
| Type | Role scenario |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). Eight orders, two of them Stat. |
| Test data | As in the steps |
| Requirements | REQ-LAB-02, REQ-LAB-03, REQ-RES-02 |
| Related cases | LAB-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open the lab orders. | Eight orders; the two Stat orders can be told apart at once. |
| 2 | Mark the Stat samples as collected and enter their results. | Resulted; the doctors see them to review. |
| 3 | Do the other six. | Each result is on the right order; the count of tests to process is 0. |
| 4 | Print one report. | Equal to the screen. |
| 5 | Open /imaging and send an imaging report (API). | Forbidden page, 403. |

<a id="acc-l-00"></a>
#### ACC-L-00 · LabTechnician: every permitted page opens, and the menu offers no other

| Field | |
| --- | --- |
| Module | Security |
| User role | LabTechnician |
| Type | Access, positive |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | As in the steps |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open each link of the menu. | Each page opens. The menu has no link that ends in a Forbidden page. |
| 2 | Enter these addresses: /lab/orders, /lab/panels, /results. | Each opens without an error. |

<a id="acc-l-pat"></a>
#### ACC-L-PAT · LabTechnician is refused in Patients

| Field | |
| --- | --- |
| Module | Patients |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 17 of 17 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /patient-links, /patients, /patients/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/patient-link-requests/pending; POST /api/patient-link-requests/{id}/approve; POST /api/patient-link-requests/{id}/reject; DELETE /api/patients/{id}. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-apt"></a>
#### ACC-L-APT · LabTechnician is refused in Appointments and boards

| Field | |
| --- | --- |
| Module | Appointments |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /appointments, /appointments/calendar, /appointments/create, /appointments/overlaps, /doctor-queue, /reception, /triage. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/appointments; POST /api/appointments; PUT /api/appointments/{id}; POST /api/appointments/{id}/vitals. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-sch"></a>
#### ACC-L-SCH · LabTechnician is refused in Doctor schedules

| Field | |
| --- | --- |
| Module | Doctor schedules |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 12 of 12 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /schedules, /schedules/affected. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/calendar-feed; POST /api/calendar-feed; DELETE /api/calendar-feed; DELETE /api/doctor-schedules/{doctorUserId}/date-changes/{id}. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-enc"></a>
#### ACC-L-ENC · LabTechnician is refused in Encounters

| Field | |
| --- | --- |
| Module | Encounters |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 13 of 13 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /encounters, /encounters/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/encounters; POST /api/encounters; PUT /api/encounters/{id}; POST /api/encounters/{id}/vitals. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-lab"></a>
#### ACC-L-LAB · LabTechnician is refused in Laboratory beyond the permitted functions

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 4 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /lab/orders/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: POST /api/lab-orders; PATCH /api/lab-orders/{id}/cancel; PATCH /api/lab-panels/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-img"></a>
#### ACC-L-IMG · LabTechnician is refused in Radiology

| Field | |
| --- | --- |
| Module | Radiology |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 7 of 7 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /imaging, /imaging/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/imaging-requests; POST /api/imaging-requests; PATCH /api/imaging-requests/{id}/status; POST /api/imaging-requests/{id}/report. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-res"></a>
#### ACC-L-RES · LabTechnician is refused in Results beyond the permitted functions

| Field | |
| --- | --- |
| Module | Results |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 1 of 2 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: POST /api/results/{kind}/{id}/review. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-pha"></a>
#### ACC-L-PHA · LabTechnician is refused in Pharmacy

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /medications, /medications/create, /prescriptions, /prescriptions/create, /prescriptions/queue. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/medications; POST /api/medications; PUT /api/medications/{id}; PATCH /api/prescriptions/{id}/cancel. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-bil"></a>
#### ACC-L-BIL · LabTechnician is refused in Billing

| Field | |
| --- | --- |
| Module | Billing |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 23 of 23 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /billing/automatic-charges, /billing/charge-items, /billing/invoices, /billing/invoices/create, /billing/unbilled. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/automatic-charges/prices/{source}; PUT /api/automatic-charges/prices/{source}; POST /api/automatic-charges/open/{id}/bill; POST /api/invoices/{id}/payments. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-fin"></a>
#### ACC-L-FIN · LabTechnician is refused in Finance

| Field | |
| --- | --- |
| Module | Finance |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 28 of 28 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /finance/cashier, /finance/credit-notes, /finance/refunds, /finance/reports, /finance/rules, /finance/shifts. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/finance/rules; PUT /api/finance/rules; POST /api/finance/refunds; POST /api/finance/shifts/{id}/review. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-ins"></a>
#### ACC-L-INS · LabTechnician is refused in Insurance

| Field | |
| --- | --- |
| Module | Insurance |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /insurance/providers. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/insurance/providers; POST /api/insurance/providers; PATCH /api/insurance/providers/{id}/toggle-active; PATCH /api/insurance/claims/{id}/status. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-wrd"></a>
#### ACC-L-WRD · LabTechnician is refused in Wards and beds

| Field | |
| --- | --- |
| Module | Wards and beds |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 13 of 13 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /beds/wards, /beds/wards/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/beds/{id}; PATCH /api/beds/{id}/status; PATCH /api/beds/{id}/toggle-active; POST /api/wards/{wardId}/beds. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-inp"></a>
#### ACC-L-INP · LabTechnician is refused in Inpatients

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 16 of 16 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /inpatients, /inpatients/admit, /inpatients/medication, /inpatients/past. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/inpatients; POST /api/inpatients; POST /api/inpatients/register/{allocationId}; POST /api/inpatients/medication/doses/{doseId}/void. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-inv"></a>
#### ACC-L-INV · LabTechnician is refused in Inventory

| Field | |
| --- | --- |
| Module | Inventory |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 19 of 19 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /inventory/categories, /inventory/checks, /inventory/items, /inventory/items/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/inventory/categories; POST /api/inventory/categories; PATCH /api/inventory/categories/{id}/toggle-active; POST /api/inventory/shortages/{id}/resolve. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-pro"></a>
#### ACC-L-PRO · LabTechnician is refused in Purchasing

| Field | |
| --- | --- |
| Module | Purchasing |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /supply-chain/purchase-orders, /supply-chain/purchase-orders/create, /supply-chain/suppliers. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/purchase-orders; POST /api/purchase-orders; PATCH /api/purchase-orders/{id}/submit; PATCH /api/suppliers/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-hr"></a>
#### ACC-L-HR · LabTechnician is refused in Human resources

| Field | |
| --- | --- |
| Module | Human resources |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 15 of 15 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /hr, /hr/departments, /hr/leave. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/hr/summary; POST /api/hr/departments; POST /api/hr/departments/{id}/toggle-active; POST /api/hr/leave-requests/{id}/cancel. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-adm"></a>
#### ACC-L-ADM · LabTechnician is refused in Accounts and settings

| Field | |
| --- | --- |
| Module | Administration |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 30 of 30 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /doctors, /messages, /nurses, /settings, /settings/messages, /system-status, /users. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /diagnostics/database; POST /api/messages/{id}/retry; POST /api/messages/{id}/set-aside; POST /api/users/{id}/reset-password. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-por"></a>
#### ACC-L-POR · LabTechnician is refused in Patient portal

| Field | |
| --- | --- |
| Module | Patient portal |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 17 of 17 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /portal, /portal/appointments, /portal/doctors, /portal/prescriptions, /portal/profile, /portal/visits. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/portal/link-request; POST /api/portal/link-request; DELETE /api/portal/link-request; POST /api/portal/session. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-rep"></a>
#### ACC-L-REP · LabTechnician is refused in Reports and predictions

| Field | |
| --- | --- |
| Module | Reports |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /predictive, /predictive/readmission, /predictive/stock, /reports, /reports/inventory, /reports/occupancy, /reports/patients, /reports/revenue. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/analytics/dashboard. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-qua"></a>
#### ACC-L-QUA · LabTechnician is refused in Quality

| Field | |
| --- | --- |
| Module | Quality |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 12 of 12 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /quality, /quality/feedback. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/quality/summary; POST /api/quality/incidents; POST /api/quality/incidents/{id}/assign; POST /api/quality/feedback. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-fac"></a>
#### ACC-L-FAC · LabTechnician is refused in Facilities

| Field | |
| --- | --- |
| Module | Facilities |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 18 of 18 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /facilities/equipment, /facilities/maintenance, /facilities/rooms. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/facilities/rooms; POST /api/facilities/rooms; PATCH /api/facilities/rooms/{id}/toggle-active; PATCH /api/facilities/maintenance-requests/{id}/close. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-l-aud"></a>
#### ACC-L-AUD · LabTechnician is refused in Audit

| Field | |
| --- | --- |
| Module | Audit |
| User role | LabTechnician |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | 4 of 4 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /audit. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/audit-entries; POST /api/audit-entries. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

### Radiologist

Imaging, performing and reporting. Section 4 lists what this role may do, see and approve.

**Module and workflow cases with this role:** IMG-002, IMG-003, IMG-006, E2E-03.

<a id="rol-rad-01"></a>
#### ROL-RAD-01 · An imaging list

| Field | |
| --- | --- |
| Module | Radiology |
| User role | Radiologist |
| Type | Role scenario |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). Five requests of different kinds. |
| Test data | As in the steps |
| Requirements | REQ-IMG-01, REQ-IMG-02, REQ-RES-02 |
| Related cases | IMG-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open the imaging list. | Five requests with kind, body part and priority. |
| 2 | Schedule and acquire each. | States change on the doctor's page too. |
| 3 | Report each. | Reported; the doctors see five reports to review. |
| 4 | Open /lab/orders. | Forbidden page. |
| 5 | Read laboratory results and send one (API). | 403. |

<a id="acc-ra-00"></a>
#### ACC-RA-00 · Radiologist: every permitted page opens, and the menu offers no other

| Field | |
| --- | --- |
| Module | Security |
| User role | Radiologist |
| Type | Access, positive |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | As in the steps |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open each link of the menu. | Each page opens. The menu has no link that ends in a Forbidden page. |
| 2 | Enter these addresses: /imaging, /lab/panels, /results. | Each opens without an error. |

<a id="acc-ra-pat"></a>
#### ACC-RA-PAT · Radiologist is refused in Patients

| Field | |
| --- | --- |
| Module | Patients |
| User role | Radiologist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 17 of 17 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /patient-links, /patients, /patients/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/patient-link-requests/pending; POST /api/patient-link-requests/{id}/approve; POST /api/patient-link-requests/{id}/reject; DELETE /api/patients/{id}. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-apt"></a>
#### ACC-RA-APT · Radiologist is refused in Appointments and boards

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Radiologist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /appointments, /appointments/calendar, /appointments/create, /appointments/overlaps, /doctor-queue, /reception, /triage. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/appointments; POST /api/appointments; PUT /api/appointments/{id}; POST /api/appointments/{id}/vitals. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-sch"></a>
#### ACC-RA-SCH · Radiologist is refused in Doctor schedules

| Field | |
| --- | --- |
| Module | Doctor schedules |
| User role | Radiologist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 12 of 12 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /schedules, /schedules/affected. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/calendar-feed; POST /api/calendar-feed; DELETE /api/calendar-feed; DELETE /api/doctor-schedules/{doctorUserId}/date-changes/{id}. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-enc"></a>
#### ACC-RA-ENC · Radiologist is refused in Encounters

| Field | |
| --- | --- |
| Module | Encounters |
| User role | Radiologist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 13 of 13 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /encounters, /encounters/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/encounters; POST /api/encounters; PUT /api/encounters/{id}; POST /api/encounters/{id}/vitals. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-lab"></a>
#### ACC-RA-LAB · Radiologist is refused in Laboratory beyond the permitted functions

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | Radiologist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 9 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /lab/orders, /lab/orders/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/lab-orders; POST /api/lab-orders; PATCH /api/lab-orders/{id}/collect; PATCH /api/lab-panels/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-img"></a>
#### ACC-RA-IMG · Radiologist is refused in Radiology beyond the permitted functions

| Field | |
| --- | --- |
| Module | Radiology |
| User role | Radiologist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 2 of 7 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /imaging/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: POST /api/imaging-requests; PATCH /api/imaging-requests/{id}/cancel. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-res"></a>
#### ACC-RA-RES · Radiologist is refused in Results beyond the permitted functions

| Field | |
| --- | --- |
| Module | Results |
| User role | Radiologist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 1 of 2 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: POST /api/results/{kind}/{id}/review. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-pha"></a>
#### ACC-RA-PHA · Radiologist is refused in Pharmacy

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Radiologist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /medications, /medications/create, /prescriptions, /prescriptions/create, /prescriptions/queue. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/medications; POST /api/medications; PUT /api/medications/{id}; PATCH /api/prescriptions/{id}/cancel. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-bil"></a>
#### ACC-RA-BIL · Radiologist is refused in Billing

| Field | |
| --- | --- |
| Module | Billing |
| User role | Radiologist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 23 of 23 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /billing/automatic-charges, /billing/charge-items, /billing/invoices, /billing/invoices/create, /billing/unbilled. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/automatic-charges/prices/{source}; PUT /api/automatic-charges/prices/{source}; POST /api/automatic-charges/open/{id}/bill; POST /api/invoices/{id}/payments. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-fin"></a>
#### ACC-RA-FIN · Radiologist is refused in Finance

| Field | |
| --- | --- |
| Module | Finance |
| User role | Radiologist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 28 of 28 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /finance/cashier, /finance/credit-notes, /finance/refunds, /finance/reports, /finance/rules, /finance/shifts. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/finance/rules; PUT /api/finance/rules; POST /api/finance/refunds; POST /api/finance/shifts/{id}/review. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-ins"></a>
#### ACC-RA-INS · Radiologist is refused in Insurance

| Field | |
| --- | --- |
| Module | Insurance |
| User role | Radiologist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /insurance/providers. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/insurance/providers; POST /api/insurance/providers; PATCH /api/insurance/providers/{id}/toggle-active; PATCH /api/insurance/claims/{id}/status. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-wrd"></a>
#### ACC-RA-WRD · Radiologist is refused in Wards and beds

| Field | |
| --- | --- |
| Module | Wards and beds |
| User role | Radiologist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 13 of 13 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /beds/wards, /beds/wards/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/beds/{id}; PATCH /api/beds/{id}/status; PATCH /api/beds/{id}/toggle-active; POST /api/wards/{wardId}/beds. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-inp"></a>
#### ACC-RA-INP · Radiologist is refused in Inpatients

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Radiologist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 16 of 16 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /inpatients, /inpatients/admit, /inpatients/medication, /inpatients/past. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/inpatients; POST /api/inpatients; POST /api/inpatients/register/{allocationId}; POST /api/inpatients/medication/doses/{doseId}/void. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-inv"></a>
#### ACC-RA-INV · Radiologist is refused in Inventory

| Field | |
| --- | --- |
| Module | Inventory |
| User role | Radiologist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 19 of 19 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /inventory/categories, /inventory/checks, /inventory/items, /inventory/items/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/inventory/categories; POST /api/inventory/categories; PATCH /api/inventory/categories/{id}/toggle-active; POST /api/inventory/shortages/{id}/resolve. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-pro"></a>
#### ACC-RA-PRO · Radiologist is refused in Purchasing

| Field | |
| --- | --- |
| Module | Purchasing |
| User role | Radiologist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /supply-chain/purchase-orders, /supply-chain/purchase-orders/create, /supply-chain/suppliers. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/purchase-orders; POST /api/purchase-orders; PATCH /api/purchase-orders/{id}/submit; PATCH /api/suppliers/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-hr"></a>
#### ACC-RA-HR · Radiologist is refused in Human resources

| Field | |
| --- | --- |
| Module | Human resources |
| User role | Radiologist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 15 of 15 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /hr, /hr/departments, /hr/leave. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/hr/summary; POST /api/hr/departments; POST /api/hr/departments/{id}/toggle-active; POST /api/hr/leave-requests/{id}/cancel. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-adm"></a>
#### ACC-RA-ADM · Radiologist is refused in Accounts and settings

| Field | |
| --- | --- |
| Module | Administration |
| User role | Radiologist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 30 of 30 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /doctors, /messages, /nurses, /settings, /settings/messages, /system-status, /users. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /diagnostics/database; POST /api/messages/{id}/retry; POST /api/messages/{id}/set-aside; POST /api/users/{id}/reset-password. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-por"></a>
#### ACC-RA-POR · Radiologist is refused in Patient portal

| Field | |
| --- | --- |
| Module | Patient portal |
| User role | Radiologist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 17 of 17 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /portal, /portal/appointments, /portal/doctors, /portal/prescriptions, /portal/profile, /portal/visits. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/portal/link-request; POST /api/portal/link-request; DELETE /api/portal/link-request; POST /api/portal/session. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-rep"></a>
#### ACC-RA-REP · Radiologist is refused in Reports and predictions

| Field | |
| --- | --- |
| Module | Reports |
| User role | Radiologist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /predictive, /predictive/readmission, /predictive/stock, /reports, /reports/inventory, /reports/occupancy, /reports/patients, /reports/revenue. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/analytics/dashboard. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-qua"></a>
#### ACC-RA-QUA · Radiologist is refused in Quality

| Field | |
| --- | --- |
| Module | Quality |
| User role | Radiologist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 12 of 12 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /quality, /quality/feedback. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/quality/summary; POST /api/quality/incidents; POST /api/quality/incidents/{id}/assign; POST /api/quality/feedback. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-fac"></a>
#### ACC-RA-FAC · Radiologist is refused in Facilities

| Field | |
| --- | --- |
| Module | Facilities |
| User role | Radiologist |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 18 of 18 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /facilities/equipment, /facilities/maintenance, /facilities/rooms. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/facilities/rooms; POST /api/facilities/rooms; PATCH /api/facilities/rooms/{id}/toggle-active; PATCH /api/facilities/maintenance-requests/{id}/close. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ra-aud"></a>
#### ACC-RA-AUD · Radiologist is refused in Audit

| Field | |
| --- | --- |
| Module | Audit |
| User role | Radiologist |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | 4 of 4 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /audit. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/audit-entries; POST /api/audit-entries. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

### AccountsManager

Billing, cashier, insurance and finance. Section 4 lists what this role may do, see and approve.

**Module and workflow cases with this role:** BIL-001, BIL-002, BIL-003, BIL-004, BIL-005, BIL-006, BIL-007, BIL-008, BIL-009, BIL-012, FIN-001, FIN-002, FIN-003, FIN-004, FIN-005, FIN-006, FIN-007, FIN-008, FIN-009, FIN-010, INS-001, INS-002, INS-003, INS-004, INS-005, INS-006, INV-007, REP-003, REP-007, E2E-01, E2E-02, E2E-03, E2E-04, E2E-05, E2E-06, E2E-07, E2E-08, E2E-09, E2E-10, E2E-11.

<a id="rol-acc-01"></a>
#### ROL-ACC-01 · A cashier's day

| Field | |
| --- | --- |
| Module | Billing |
| User role | AccountsManager |
| Type | Role scenario |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | As in the steps |
| Requirements | REQ-BIL-01, REQ-BIL-05, REQ-FIN-04 |
| Related cases | BIL-007, FIN-007 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open the shift with 100.00. | Open. |
| 2 | Check and issue three drafts. | Issued with numbers. |
| 3 | Under To Invoice, price or dismiss two unpriced services. | The list is empty. |
| 4 | Take one payment in cash and one by phone. | Receipts; expected cash rises only by the cash. |
| 5 | Ask for a refund. | Requested; it waits for the Admin. |
| 6 | Count and close the shift. | No difference; the shift waits for review. |
| 7 | Open Collections for today. | Equal to the shift. |

<a id="rol-acc-02"></a>
#### ROL-ACC-02 · End of month

| Field | |
| --- | --- |
| Module | Insurance |
| User role | AccountsManager |
| Type | Role scenario |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | As in the steps |
| Requirements | REQ-INS-02, REQ-FIN-05 |
| Related cases | INS-002, FIN-009 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open Balances by age. | The sum equals the open balance on the dashboard. |
| 2 | Follow the oldest debt to its invoice. | Amount and dates agree. |
| 3 | Compare Corrections with the lists of refunds and credit notes. | The same entries and sums. |
| 4 | Open the open claims of the month. | Each has a state and its invoice. |
| 5 | Open the check. | No disagreement. |

<a id="acc-ac-00"></a>
#### ACC-AC-00 · AccountsManager: every permitted page opens, and the menu offers no other

| Field | |
| --- | --- |
| Module | Security |
| User role | AccountsManager |
| Type | Access, positive |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | As in the steps |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open each link of the menu. | Each page opens. The menu has no link that ends in a Forbidden page. |
| 2 | Enter these addresses: /billing/automatic-charges, /billing/charge-items, /billing/invoices, /billing/invoices/create, /billing/unbilled, /finance/cashier, /finance/credit-notes, /finance/refunds, /finance/reports, /finance/shifts, /insurance/providers, /inventory/items, /reports, /reports/inventory, /reports/occupancy, /reports/patients, /reports/revenue, /supply-chain/purchase-orders, /supply-chain/purchase-orders/create, /supply-chain/suppliers. | Each opens without an error. |

<a id="acc-ac-pat"></a>
#### ACC-AC-PAT · AccountsManager is refused in Patients beyond the permitted functions

| Field | |
| --- | --- |
| Module | Patients |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 14 of 17 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /patient-links, /patients, /patients/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/patient-link-requests/pending; POST /api/patient-link-requests/{id}/approve; POST /api/patient-link-requests/{id}/reject; DELETE /api/patients/{id}. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-apt"></a>
#### ACC-AC-APT · AccountsManager is refused in Appointments and boards

| Field | |
| --- | --- |
| Module | Appointments |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /appointments, /appointments/calendar, /appointments/create, /appointments/overlaps, /doctor-queue, /reception, /triage. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/appointments; POST /api/appointments; PUT /api/appointments/{id}; POST /api/appointments/{id}/vitals. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-sch"></a>
#### ACC-AC-SCH · AccountsManager is refused in Doctor schedules

| Field | |
| --- | --- |
| Module | Doctor schedules |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 12 of 12 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /schedules, /schedules/affected. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/calendar-feed; POST /api/calendar-feed; DELETE /api/calendar-feed; DELETE /api/doctor-schedules/{doctorUserId}/date-changes/{id}. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-enc"></a>
#### ACC-AC-ENC · AccountsManager is refused in Encounters

| Field | |
| --- | --- |
| Module | Encounters |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 13 of 13 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /encounters, /encounters/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/encounters; POST /api/encounters; PUT /api/encounters/{id}; POST /api/encounters/{id}/vitals. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-lab"></a>
#### ACC-AC-LAB · AccountsManager is refused in Laboratory

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /lab/orders, /lab/orders/create, /lab/panels. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/lab-orders; POST /api/lab-orders; PATCH /api/lab-orders/{id}/collect; PATCH /api/lab-panels/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-img"></a>
#### ACC-AC-IMG · AccountsManager is refused in Radiology

| Field | |
| --- | --- |
| Module | Radiology |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 7 of 7 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /imaging, /imaging/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/imaging-requests; POST /api/imaging-requests; PATCH /api/imaging-requests/{id}/status; POST /api/imaging-requests/{id}/report. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-res"></a>
#### ACC-AC-RES · AccountsManager is refused in Results

| Field | |
| --- | --- |
| Module | Results |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 2 of 2 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /results. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/results; POST /api/results/{kind}/{id}/review. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-pha"></a>
#### ACC-AC-PHA · AccountsManager is refused in Pharmacy

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /medications, /medications/create, /prescriptions, /prescriptions/create, /prescriptions/queue. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/medications; POST /api/medications; PUT /api/medications/{id}; PATCH /api/prescriptions/{id}/cancel. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-bil"></a>
#### ACC-AC-BIL · AccountsManager is refused in Billing beyond the permitted functions

| Field | |
| --- | --- |
| Module | Billing |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 4 of 23 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: PUT /api/automatic-charges/prices/{source}; POST /api/charge-items; PATCH /api/charge-items/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-fin"></a>
#### ACC-AC-FIN · AccountsManager is refused in Finance beyond the permitted functions

| Field | |
| --- | --- |
| Module | Finance |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 1 of 28 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /finance/rules. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: PUT /api/finance/rules. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-ins"></a>
#### ACC-AC-INS · AccountsManager is refused in Insurance beyond the permitted functions

| Field | |
| --- | --- |
| Module | Insurance |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 2 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: POST /api/insurance/providers; PATCH /api/insurance/providers/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-wrd"></a>
#### ACC-AC-WRD · AccountsManager is refused in Wards and beds

| Field | |
| --- | --- |
| Module | Wards and beds |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 13 of 13 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /beds/wards, /beds/wards/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/beds/{id}; PATCH /api/beds/{id}/status; PATCH /api/beds/{id}/toggle-active; POST /api/wards/{wardId}/beds. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-inp"></a>
#### ACC-AC-INP · AccountsManager is refused in Inpatients

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 16 of 16 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /inpatients, /inpatients/admit, /inpatients/medication, /inpatients/past. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/inpatients; POST /api/inpatients; POST /api/inpatients/register/{allocationId}; POST /api/inpatients/medication/doses/{doseId}/void. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-inv"></a>
#### ACC-AC-INV · AccountsManager is refused in Inventory beyond the permitted functions

| Field | |
| --- | --- |
| Module | Inventory |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 13 of 19 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /inventory/categories, /inventory/checks, /inventory/items/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/inventory/categories; POST /api/inventory/categories; PATCH /api/inventory/categories/{id}/toggle-active; POST /api/inventory/shortages/{id}/resolve. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-pro"></a>
#### ACC-AC-PRO · AccountsManager is refused in Purchasing beyond the permitted functions

| Field | |
| --- | --- |
| Module | Purchasing |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 4 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send with this role's token and ids of existing records: PATCH /api/purchase-orders/{id}/approve; POST /api/purchase-orders/{id}/receive; PATCH /api/suppliers/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-hr"></a>
#### ACC-AC-HR · AccountsManager is refused in Human resources

| Field | |
| --- | --- |
| Module | Human resources |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 15 of 15 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /hr, /hr/departments, /hr/leave. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/hr/summary; POST /api/hr/departments; POST /api/hr/departments/{id}/toggle-active; POST /api/hr/leave-requests/{id}/cancel. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-adm"></a>
#### ACC-AC-ADM · AccountsManager is refused in Accounts and settings

| Field | |
| --- | --- |
| Module | Administration |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 30 of 30 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /doctors, /messages, /nurses, /settings, /settings/messages, /system-status, /users. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /diagnostics/database; POST /api/messages/{id}/retry; POST /api/messages/{id}/set-aside; POST /api/users/{id}/reset-password. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-por"></a>
#### ACC-AC-POR · AccountsManager is refused in Patient portal

| Field | |
| --- | --- |
| Module | Patient portal |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 17 of 17 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /portal, /portal/appointments, /portal/doctors, /portal/prescriptions, /portal/profile, /portal/visits. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/portal/link-request; POST /api/portal/link-request; DELETE /api/portal/link-request; POST /api/portal/session. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-rep"></a>
#### ACC-AC-REP · AccountsManager is refused in Reports and predictions beyond the permitted functions

| Field | |
| --- | --- |
| Module | Reports |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 5 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /predictive, /predictive/readmission, /predictive/stock. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/predictive/summary. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-qua"></a>
#### ACC-AC-QUA · AccountsManager is refused in Quality

| Field | |
| --- | --- |
| Module | Quality |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 12 of 12 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /quality, /quality/feedback. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/quality/summary; POST /api/quality/incidents; POST /api/quality/incidents/{id}/assign; POST /api/quality/feedback. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-fac"></a>
#### ACC-AC-FAC · AccountsManager is refused in Facilities

| Field | |
| --- | --- |
| Module | Facilities |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 18 of 18 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /facilities/equipment, /facilities/maintenance, /facilities/rooms. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/facilities/rooms; POST /api/facilities/rooms; PATCH /api/facilities/rooms/{id}/toggle-active; PATCH /api/facilities/maintenance-requests/{id}/close. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-ac-aud"></a>
#### ACC-AC-AUD · AccountsManager is refused in Audit

| Field | |
| --- | --- |
| Module | Audit |
| User role | AccountsManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 4 of 4 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /audit. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/audit-entries; POST /api/audit-entries. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

### HRManager

Staff records. Section 4 lists what this role may do, see and approve.

**Module and workflow cases with this role:** HR-001, HR-002, HR-003, HR-004, HR-005, HR-006, HR-007, E2E-14.

<a id="rol-hrm-01"></a>
#### ROL-HRM-01 · A month in HR

| Field | |
| --- | --- |
| Module | Human resources |
| User role | HRManager |
| Type | Role scenario |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | As in the steps |
| Requirements | REQ-HR-01, REQ-HR-02 |
| Related cases | HR-001, HR-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Add an employee record for a new account. | Next EMP number. |
| 2 | Look for a change of department and salary. | Record whether it can be changed, or only the status (Q-02). |
| 3 | Approve one leave and reject another with a note. | States and reviewer are shown. |
| 4 | Pass the affected appointments of the doctor to reception. | Reception sees the same list. |
| 5 | End one contract. | Terminated; the account is ended as in HR-006. |

<a id="rol-hrm-02"></a>
#### ROL-HRM-02 · HR sees no patients and makes no accounts

| Field | |
| --- | --- |
| Module | Security |
| User role | HRManager |
| Type | Negative permission |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | As in the steps |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open /patients, /billing/invoices and /users. | Forbidden page each. |
| 2 | Send GET /api/patients and POST /api/users. | 403 each. |
| 3 | Look at the menu. | Only dashboard, HR, notices and own account. |

<a id="acc-hr-00"></a>
#### ACC-HR-00 · HRManager: every permitted page opens, and the menu offers no other

| Field | |
| --- | --- |
| Module | Security |
| User role | HRManager |
| Type | Access, positive |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | As in the steps |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open each link of the menu. | Each page opens. The menu has no link that ends in a Forbidden page. |
| 2 | Enter these addresses: /hr, /hr/departments, /hr/leave. | Each opens without an error. |

<a id="acc-hr-pat"></a>
#### ACC-HR-PAT · HRManager is refused in Patients

| Field | |
| --- | --- |
| Module | Patients |
| User role | HRManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 17 of 17 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /patient-links, /patients, /patients/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/patient-link-requests/pending; POST /api/patient-link-requests/{id}/approve; POST /api/patient-link-requests/{id}/reject; DELETE /api/patients/{id}. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-apt"></a>
#### ACC-HR-APT · HRManager is refused in Appointments and boards

| Field | |
| --- | --- |
| Module | Appointments |
| User role | HRManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /appointments, /appointments/calendar, /appointments/create, /appointments/overlaps, /doctor-queue, /reception, /triage. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/appointments; POST /api/appointments; PUT /api/appointments/{id}; POST /api/appointments/{id}/vitals. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-sch"></a>
#### ACC-HR-SCH · HRManager is refused in Doctor schedules

| Field | |
| --- | --- |
| Module | Doctor schedules |
| User role | HRManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 12 of 12 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /schedules, /schedules/affected. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/calendar-feed; POST /api/calendar-feed; DELETE /api/calendar-feed; DELETE /api/doctor-schedules/{doctorUserId}/date-changes/{id}. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-enc"></a>
#### ACC-HR-ENC · HRManager is refused in Encounters

| Field | |
| --- | --- |
| Module | Encounters |
| User role | HRManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 13 of 13 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /encounters, /encounters/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/encounters; POST /api/encounters; PUT /api/encounters/{id}; POST /api/encounters/{id}/vitals. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-lab"></a>
#### ACC-HR-LAB · HRManager is refused in Laboratory

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | HRManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /lab/orders, /lab/orders/create, /lab/panels. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/lab-orders; POST /api/lab-orders; PATCH /api/lab-orders/{id}/collect; PATCH /api/lab-panels/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-img"></a>
#### ACC-HR-IMG · HRManager is refused in Radiology

| Field | |
| --- | --- |
| Module | Radiology |
| User role | HRManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 7 of 7 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /imaging, /imaging/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/imaging-requests; POST /api/imaging-requests; PATCH /api/imaging-requests/{id}/status; POST /api/imaging-requests/{id}/report. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-res"></a>
#### ACC-HR-RES · HRManager is refused in Results

| Field | |
| --- | --- |
| Module | Results |
| User role | HRManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 2 of 2 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /results. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/results; POST /api/results/{kind}/{id}/review. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-pha"></a>
#### ACC-HR-PHA · HRManager is refused in Pharmacy

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | HRManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /medications, /medications/create, /prescriptions, /prescriptions/create, /prescriptions/queue. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/medications; POST /api/medications; PUT /api/medications/{id}; PATCH /api/prescriptions/{id}/cancel. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-bil"></a>
#### ACC-HR-BIL · HRManager is refused in Billing

| Field | |
| --- | --- |
| Module | Billing |
| User role | HRManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 23 of 23 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /billing/automatic-charges, /billing/charge-items, /billing/invoices, /billing/invoices/create, /billing/unbilled. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/automatic-charges/prices/{source}; PUT /api/automatic-charges/prices/{source}; POST /api/automatic-charges/open/{id}/bill; POST /api/invoices/{id}/payments. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-fin"></a>
#### ACC-HR-FIN · HRManager is refused in Finance

| Field | |
| --- | --- |
| Module | Finance |
| User role | HRManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 28 of 28 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /finance/cashier, /finance/credit-notes, /finance/refunds, /finance/reports, /finance/rules, /finance/shifts. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/finance/rules; PUT /api/finance/rules; POST /api/finance/refunds; POST /api/finance/shifts/{id}/review. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-ins"></a>
#### ACC-HR-INS · HRManager is refused in Insurance

| Field | |
| --- | --- |
| Module | Insurance |
| User role | HRManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /insurance/providers. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/insurance/providers; POST /api/insurance/providers; PATCH /api/insurance/providers/{id}/toggle-active; PATCH /api/insurance/claims/{id}/status. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-wrd"></a>
#### ACC-HR-WRD · HRManager is refused in Wards and beds

| Field | |
| --- | --- |
| Module | Wards and beds |
| User role | HRManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 13 of 13 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /beds/wards, /beds/wards/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/beds/{id}; PATCH /api/beds/{id}/status; PATCH /api/beds/{id}/toggle-active; POST /api/wards/{wardId}/beds. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-inp"></a>
#### ACC-HR-INP · HRManager is refused in Inpatients

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | HRManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 16 of 16 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /inpatients, /inpatients/admit, /inpatients/medication, /inpatients/past. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/inpatients; POST /api/inpatients; POST /api/inpatients/register/{allocationId}; POST /api/inpatients/medication/doses/{doseId}/void. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-inv"></a>
#### ACC-HR-INV · HRManager is refused in Inventory

| Field | |
| --- | --- |
| Module | Inventory |
| User role | HRManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 19 of 19 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /inventory/categories, /inventory/checks, /inventory/items, /inventory/items/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/inventory/categories; POST /api/inventory/categories; PATCH /api/inventory/categories/{id}/toggle-active; POST /api/inventory/shortages/{id}/resolve. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-pro"></a>
#### ACC-HR-PRO · HRManager is refused in Purchasing

| Field | |
| --- | --- |
| Module | Purchasing |
| User role | HRManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /supply-chain/purchase-orders, /supply-chain/purchase-orders/create, /supply-chain/suppliers. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/purchase-orders; POST /api/purchase-orders; PATCH /api/purchase-orders/{id}/submit; PATCH /api/suppliers/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-adm"></a>
#### ACC-HR-ADM · HRManager is refused in Accounts and settings

| Field | |
| --- | --- |
| Module | Administration |
| User role | HRManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 30 of 30 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /doctors, /messages, /nurses, /settings, /settings/messages, /system-status, /users. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /diagnostics/database; POST /api/messages/{id}/retry; POST /api/messages/{id}/set-aside; POST /api/users/{id}/reset-password. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-por"></a>
#### ACC-HR-POR · HRManager is refused in Patient portal

| Field | |
| --- | --- |
| Module | Patient portal |
| User role | HRManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 17 of 17 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /portal, /portal/appointments, /portal/doctors, /portal/prescriptions, /portal/profile, /portal/visits. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/portal/link-request; POST /api/portal/link-request; DELETE /api/portal/link-request; POST /api/portal/session. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-rep"></a>
#### ACC-HR-REP · HRManager is refused in Reports and predictions

| Field | |
| --- | --- |
| Module | Reports |
| User role | HRManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /predictive, /predictive/readmission, /predictive/stock, /reports, /reports/inventory, /reports/occupancy, /reports/patients, /reports/revenue. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/analytics/dashboard. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-qua"></a>
#### ACC-HR-QUA · HRManager is refused in Quality

| Field | |
| --- | --- |
| Module | Quality |
| User role | HRManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 12 of 12 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /quality, /quality/feedback. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/quality/summary; POST /api/quality/incidents; POST /api/quality/incidents/{id}/assign; POST /api/quality/feedback. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-fac"></a>
#### ACC-HR-FAC · HRManager is refused in Facilities

| Field | |
| --- | --- |
| Module | Facilities |
| User role | HRManager |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 18 of 18 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /facilities/equipment, /facilities/maintenance, /facilities/rooms. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/facilities/rooms; POST /api/facilities/rooms; PATCH /api/facilities/rooms/{id}/toggle-active; PATCH /api/facilities/maintenance-requests/{id}/close. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-hr-aud"></a>
#### ACC-HR-AUD · HRManager is refused in Audit

| Field | |
| --- | --- |
| Module | Audit |
| User role | HRManager |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | 4 of 4 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /audit. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/audit-entries; POST /api/audit-entries. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

### Patient

Uses the portal. Section 4 lists what this role may do, see and approve.

**Module and workflow cases with this role:** PAT-016, POR-001, POR-003, POR-004, POR-005, POR-006, E2E-13, E2E-14.

<a id="rol-pat-01"></a>
#### ROL-PAT-01 · A patient uses the portal on a phone

| Field | |
| --- | --- |
| Module | Patient portal |
| User role | Patient |
| Type | Role scenario |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | As in the steps |
| Requirements | REQ-POR-02, REQ-POR-03 |
| Related cases | POR-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Sign in on a phone of 375 px. | The overview shows the next appointment without sideways scrolling. |
| 2 | Move the appointment to another free time. | Confirmed on the page; reception sees it. |
| 3 | Open the last prescription. | Medication, dose and instructions are readable. |
| 4 | Change the phone number. | Saved. |
| 5 | Sign out and press back. | No data is shown. |

<a id="rol-pat-02"></a>
#### ROL-PAT-02 · An account without a link shows nothing

| Field | |
| --- | --- |
| Module | Security |
| User role | Patient |
| Type | Negative permission |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | As in the steps |
| Requirements | REQ-SEC-02, REQ-POR-02 |
| Related cases | SEC-09 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Sign in as qa.newportal. | Only the page for the link request. |
| 2 | Enter /portal/appointments, /portal/visits, /portal/prescriptions and /portal/profile. | The link page or a refusal; no data. |
| 3 | Send GET /api/portal/appointments and /api/portal/timeline. | Refused or empty; no other patient's data. |
| 4 | Send GET /api/patients. | 403. |

<a id="acc-pt-00"></a>
#### ACC-PT-00 · Patient: every permitted page opens, and the menu offers no other

| Field | |
| --- | --- |
| Module | Security |
| User role | Patient |
| Type | Access, positive |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | As in the steps |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open each link of the menu. | Each page opens. The menu has no link that ends in a Forbidden page. |
| 2 | Enter these addresses: /portal, /portal/appointments, /portal/doctors, /portal/prescriptions, /portal/profile, /portal/visits. | Each opens without an error. |

<a id="acc-pt-pat"></a>
#### ACC-PT-PAT · Patient is refused in Patients

| Field | |
| --- | --- |
| Module | Patients |
| User role | Patient |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 17 of 17 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /patient-links, /patients, /patients/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/patient-link-requests/pending; POST /api/patient-link-requests/{id}/approve; POST /api/patient-link-requests/{id}/reject; DELETE /api/patients/{id}. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-apt"></a>
#### ACC-PT-APT · Patient is refused in Appointments and boards

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Patient |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /appointments, /appointments/calendar, /appointments/create, /appointments/overlaps, /doctor-queue, /reception, /triage. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/appointments; POST /api/appointments; PUT /api/appointments/{id}; POST /api/appointments/{id}/vitals. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-sch"></a>
#### ACC-PT-SCH · Patient is refused in Doctor schedules

| Field | |
| --- | --- |
| Module | Doctor schedules |
| User role | Patient |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 12 of 12 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /schedules, /schedules/affected. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/calendar-feed; POST /api/calendar-feed; DELETE /api/calendar-feed; DELETE /api/doctor-schedules/{doctorUserId}/date-changes/{id}. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-enc"></a>
#### ACC-PT-ENC · Patient is refused in Encounters

| Field | |
| --- | --- |
| Module | Encounters |
| User role | Patient |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 13 of 13 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /encounters, /encounters/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/encounters; POST /api/encounters; PUT /api/encounters/{id}; POST /api/encounters/{id}/vitals. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-lab"></a>
#### ACC-PT-LAB · Patient is refused in Laboratory

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | Patient |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /lab/orders, /lab/orders/create, /lab/panels. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/lab-orders; POST /api/lab-orders; PATCH /api/lab-orders/{id}/collect; PATCH /api/lab-panels/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-img"></a>
#### ACC-PT-IMG · Patient is refused in Radiology

| Field | |
| --- | --- |
| Module | Radiology |
| User role | Patient |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 7 of 7 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /imaging, /imaging/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/imaging-requests; POST /api/imaging-requests; PATCH /api/imaging-requests/{id}/status; POST /api/imaging-requests/{id}/report. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-res"></a>
#### ACC-PT-RES · Patient is refused in Results

| Field | |
| --- | --- |
| Module | Results |
| User role | Patient |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 2 of 2 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /results. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/results; POST /api/results/{kind}/{id}/review. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-pha"></a>
#### ACC-PT-PHA · Patient is refused in Pharmacy

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Patient |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /medications, /medications/create, /prescriptions, /prescriptions/create, /prescriptions/queue. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/medications; POST /api/medications; PUT /api/medications/{id}; PATCH /api/prescriptions/{id}/cancel. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-bil"></a>
#### ACC-PT-BIL · Patient is refused in Billing

| Field | |
| --- | --- |
| Module | Billing |
| User role | Patient |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 23 of 23 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /billing/automatic-charges, /billing/charge-items, /billing/invoices, /billing/invoices/create, /billing/unbilled. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/automatic-charges/prices/{source}; PUT /api/automatic-charges/prices/{source}; POST /api/automatic-charges/open/{id}/bill; POST /api/invoices/{id}/payments. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-fin"></a>
#### ACC-PT-FIN · Patient is refused in Finance

| Field | |
| --- | --- |
| Module | Finance |
| User role | Patient |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 28 of 28 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /finance/cashier, /finance/credit-notes, /finance/refunds, /finance/reports, /finance/rules, /finance/shifts. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/finance/rules; PUT /api/finance/rules; POST /api/finance/refunds; POST /api/finance/shifts/{id}/review. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-ins"></a>
#### ACC-PT-INS · Patient is refused in Insurance

| Field | |
| --- | --- |
| Module | Insurance |
| User role | Patient |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /insurance/providers. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/insurance/providers; POST /api/insurance/providers; PATCH /api/insurance/providers/{id}/toggle-active; PATCH /api/insurance/claims/{id}/status. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-wrd"></a>
#### ACC-PT-WRD · Patient is refused in Wards and beds

| Field | |
| --- | --- |
| Module | Wards and beds |
| User role | Patient |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 13 of 13 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /beds/wards, /beds/wards/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/beds/{id}; PATCH /api/beds/{id}/status; PATCH /api/beds/{id}/toggle-active; POST /api/wards/{wardId}/beds. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-inp"></a>
#### ACC-PT-INP · Patient is refused in Inpatients

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Patient |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 16 of 16 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /inpatients, /inpatients/admit, /inpatients/medication, /inpatients/past. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/inpatients; POST /api/inpatients; POST /api/inpatients/register/{allocationId}; POST /api/inpatients/medication/doses/{doseId}/void. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-inv"></a>
#### ACC-PT-INV · Patient is refused in Inventory

| Field | |
| --- | --- |
| Module | Inventory |
| User role | Patient |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 19 of 19 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /inventory/categories, /inventory/checks, /inventory/items, /inventory/items/create. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/inventory/categories; POST /api/inventory/categories; PATCH /api/inventory/categories/{id}/toggle-active; POST /api/inventory/shortages/{id}/resolve. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-pro"></a>
#### ACC-PT-PRO · Patient is refused in Purchasing

| Field | |
| --- | --- |
| Module | Purchasing |
| User role | Patient |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 14 of 14 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /supply-chain/purchase-orders, /supply-chain/purchase-orders/create, /supply-chain/suppliers. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/purchase-orders; POST /api/purchase-orders; PATCH /api/purchase-orders/{id}/submit; PATCH /api/suppliers/{id}/toggle-active. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-hr"></a>
#### ACC-PT-HR · Patient is refused in Human resources

| Field | |
| --- | --- |
| Module | Human resources |
| User role | Patient |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 15 of 15 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /hr, /hr/departments, /hr/leave. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/hr/summary; POST /api/hr/departments; POST /api/hr/departments/{id}/toggle-active; POST /api/hr/leave-requests/{id}/cancel. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-adm"></a>
#### ACC-PT-ADM · Patient is refused in Accounts and settings

| Field | |
| --- | --- |
| Module | Administration |
| User role | Patient |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 30 of 30 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /doctors, /messages, /nurses, /settings, /settings/messages, /system-status, /users. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /diagnostics/database; POST /api/messages/{id}/retry; POST /api/messages/{id}/set-aside; POST /api/users/{id}/reset-password. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-rep"></a>
#### ACC-PT-REP · Patient is refused in Reports and predictions

| Field | |
| --- | --- |
| Module | Reports |
| User role | Patient |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 11 of 11 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /predictive, /predictive/readmission, /predictive/stock, /reports, /reports/inventory, /reports/occupancy, /reports/patients, /reports/revenue. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/analytics/dashboard. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-qua"></a>
#### ACC-PT-QUA · Patient is refused in Quality

| Field | |
| --- | --- |
| Module | Quality |
| User role | Patient |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 12 of 12 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /quality, /quality/feedback. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/quality/summary; POST /api/quality/incidents; POST /api/quality/incidents/{id}/assign; POST /api/quality/feedback. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-fac"></a>
#### ACC-PT-FAC · Patient is refused in Facilities

| Field | |
| --- | --- |
| Module | Facilities |
| User role | Patient |
| Type | Access, negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 18 of 18 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /facilities/equipment, /facilities/maintenance, /facilities/rooms. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/facilities/rooms; POST /api/facilities/rooms; PATCH /api/facilities/rooms/{id}/toggle-active; PATCH /api/facilities/maintenance-requests/{id}/close. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |

<a id="acc-pt-aud"></a>
#### ACC-PT-AUD · Patient is refused in Audit

| Field | |
| --- | --- |
| Module | Audit |
| User role | Patient |
| Type | Access, negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | 4 of 4 operations are not permitted; the workbook lists them all |
| Requirements | REQ-SEC-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look at the menu, then enter these addresses: /audit. | No menu link leads there. Each address shows the Forbidden page and no data. |
| 2 | Send with this role's token and ids of existing records: GET /api/audit-entries; POST /api/audit-entries. | 403 for each. Nothing is read or changed; the records look the same to an Admin. |
