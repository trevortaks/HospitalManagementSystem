# Module cases: operations and administration (section 6, part 3 of 3)

[Contents](README.md)

## 6. Module-based functional test cases, continued

### Theatre and surgery

<a id="thr-001"></a>
#### THR-001 · Confirm that theatre management is out of scope

| Field | |
| --- | --- |
| Module | Theatre |
| User role | Admin |
| Type | Gap |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-THR-01 |
| Related cases | E2E-09 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Search the menu, routes and API for surgery, theatre, consent, checklist and anaesthesia. | Only the room type OperatingTheatre exists. |
| 2 | Have the product owner confirm scope and, if wanted, the rules for booking, team, consent, checklist, notes and charges. | Q-01 is answered. Cases are written only then. |

<a id="thr-002"></a>
#### THR-002 · What can be recorded for an operation today

| Field | |
| --- | --- |
| Module | Theatre |
| User role | Admin, Doctor |
| Type | Workaround |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin), qa.doctor (Doctor). Room OT-1; TP-05 admitted. |
| Test data | As in the steps |
| Requirements | REQ-THR-01, REQ-FAC-01 |
| Related cases | E2E-09 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Book the surgeon's time as an appointment, record the operation in a ward round note, add a theatre charge by hand. | Each is saved in its own place; nothing links them or blocks OT-1. The limits are written down. |


### Inventory

<a id="inv-001"></a>
#### INV-001 · Create a stock item

| Field | |
| --- | --- |
| Module | Inventory |
| User role | Pharmacist |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | Category "Dressings"; item DR-01 "Bandage", unit piece, reorder level 20 |
| Requirements | REQ-INV-01 |
| Related cases | DAT-01 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Add the category and the item. | Both saved, stock 0, shown as low. |
| 2 | Add DR-01 again and an item with reorder level -1. | Both refused with a readable message. |

<a id="inv-002"></a>
#### INV-002 · Receive stock with batch and expiry

| Field | |
| --- | --- |
| Module | Inventory |
| User role | Pharmacist |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | ST-02, 50, batch A9, expires in 18 months |
| Requirements | REQ-INV-02 |
| Related cases | INT-10 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Choose Receive Stock. | Stock rises by 50; batch A9 is listed; a transaction In with user and time. |
| 2 | Receive A9 with another expiry date. | Refused. |
| 3 | Receive with an expiry date and no batch number. | Refused. |

<a id="inv-003"></a>
#### INV-003 · Issue stock to a ward

| Field | |
| --- | --- |
| Module | Inventory |
| User role | Nurse |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). DR-01 has 30. |
| Test data | As in the steps |
| Requirements | REQ-INV-02 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Issue 10 with the note "Ward W-01". | Stock 20; transaction Out by qa.nurse. |
| 2 | Issue 21. | "Insufficient stock. Available: 20"; unchanged. |
| 3 | Look for Receive and Adjust as nurse. | Not offered. |

<a id="inv-004"></a>
#### INV-004 · Remove expired stock

| Field | |
| --- | --- |
| Module | Inventory |
| User role | Pharmacist |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). ST-05 batch C1, 15, expired. |
| Test data | As in the steps |
| Requirements | REQ-INV-02 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Issue all 15 from C1. | Recorded as Waste; stock 0. |

<a id="inv-005"></a>
#### INV-005 · Correct the stock after a count

| Field | |
| --- | --- |
| Module | Inventory |
| User role | Pharmacist |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). ST-01 shows 120; 118 are counted. |
| Test data | As in the steps |
| Requirements | REQ-INV-02 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Apply Adjustment to 118 with the reason "Count". | Stock 118; transaction Adjustment of -2 with the reason. |
| 2 | Adjust to -1. | Refused. |

<a id="inv-006"></a>
#### INV-006 · Low and expiring stock

| Field | |
| --- | --- |
| Module | Inventory |
| User role | Pharmacist |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). ST-04 is 0; ST-01 batch P1 expires in 30 days. |
| Test data | As in the steps |
| Requirements | REQ-INV-03 |
| Related cases | REP-005 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open /inventory/checks, within 60 days. | P1 is listed with its quantity; within 7 days it is not. |
| 2 | Open the stock report. | ST-04 is listed as low; an item exactly at its reorder level too. |

<a id="inv-007"></a>
#### INV-007 · Accounts reads stock only

| Field | |
| --- | --- |
| Module | Inventory |
| User role | AccountsManager |
| Type | Permission |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | As in the steps |
| Requirements | REQ-INV-01 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open /inventory/items and an item. | Stock and transactions are visible. |
| 2 | Look for changes and send POST stock-in through the API. | Not offered; 403. |

<a id="inv-008"></a>
#### INV-008 · Resolve a shortage

| Field | |
| --- | --- |
| Module | Inventory |
| User role | Pharmacist |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). PHA-005 left a shortage of 5. |
| Test data | As in the steps |
| Requirements | REQ-PHA-04 |
| Related cases | PHA-005 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | On /inventory/checks count the shelf and explain "Delivery was not entered". | The shortage closes; the stock is the counted number. |
| 2 | Save another without an explanation. | Refused. |

<a id="inv-009"></a>
#### INV-009 · Requisitions, stores and valuation

| Field | |
| --- | --- |
| Module | Inventory |
| User role | Pharmacist |
| Type | Gap |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | As in the steps |
| Requirements | REQ-INV-04 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look for a request from a ward, a transfer between stores, a count sheet and a stock value. | None exists. Record for REQ-INV-04. |


### Purchasing

<a id="pro-001"></a>
#### PRO-001 · From order to stock

| Field | |
| --- | --- |
| Module | Purchasing |
| User role | Pharmacist |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | SU-01; ST-04 × 100 at 4.00 |
| Requirements | REQ-PRO-01 |
| Related cases | INT-10 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Create the order. | Draft, 400.00. |
| 2 | Submit for approval. | Submitted; it cannot be edited. |
| 3 | As pharmacist try to approve (API). | 403. |
| 4 | As admin approve. | Approved. |
| 5 | Receive 60 with batch I1 and its expiry. | PartiallyReceived; ST-04 is 60. |
| 6 | Receive 40. | Received; ST-04 is 100; two receipts. |

<a id="pro-002"></a>
#### PRO-002 · Wrong receipts

| Field | |
| --- | --- |
| Module | Purchasing |
| User role | Pharmacist |
| Type | Negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). PO-03 Approved, 50. |
| Test data | Receive 60; receive 0; receive on the Draft PO-01; receive on PO-04 |
| Requirements | REQ-PRO-02 |
| Related cases | NEG-16 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Receive 0 on PO-03. | Refused; no receipt appears and the state stays Approved. |
| 2 | Receive 60 on PO-03. | At most 50 are added; the order is Received. |
| 3 | Receive on the Draft PO-01. | Refused. |
| 4 | Receive 1 more on PO-04. | Refused; stock unchanged. |

<a id="pro-003"></a>
#### PRO-003 · Cancel an order

| Field | |
| --- | --- |
| Module | Purchasing |
| User role | Pharmacist |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). PO-01 Draft, PO-04 Received, one PartiallyReceived. |
| Test data | As in the steps |
| Requirements | REQ-PRO-01 |
| Related cases | PRO-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Cancel PO-01. | Cancelled; it cannot be submitted. |
| 2 | Cancel PO-04. | Refused. |
| 3 | Cancel the partly received one. | Record the result; received stock must stay. Confirm the rule (Q-11). |

<a id="pro-004"></a>
#### PRO-004 · Wrong orders and own approval

| Field | |
| --- | --- |
| Module | Purchasing |
| User role | Pharmacist, Admin |
| Type | Negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist), qa.admin (Admin). |
| Test data | Quantity -5; cost -1; no line; supplier SU-02 |
| Requirements | REQ-PRO-03 |
| Related cases | NEG-14 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Save each. | Refused. |
| 2 | As qa.admin create, submit and approve an order alone. | Refused at approval, or the owner confirms that it is allowed. |

<a id="pro-005"></a>
#### PRO-005 · Maintain suppliers

| Field | |
| --- | --- |
| Module | Purchasing |
| User role | Admin |
| Type | Functional |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-PRO-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Add a supplier, deactivate SU-02. | New orders offer the first and not SU-02; old orders still show it. |


### Staff records and leave

<a id="hr-001"></a>
#### HR-001 · Create an employee record

| Field | |
| --- | --- |
| Module | Human resources |
| User role | HRManager |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). qa.nurse2 has an account and no employee record. |
| Test data | "Staff nurse", FullTime, Nursing, hired today, 900.00 |
| Requirements | REQ-HR-01 |
| Related cases | ADM-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Choose Add Employee and the account. | Saved with the next EMP number. |
| 2 | Add a second record for the same account. | Not offered; refused by the API. |
| 3 | Save with a salary of -1 (API). | Refused. |

<a id="hr-002"></a>
#### HR-002 · Departments

| Field | |
| --- | --- |
| Module | Human resources |
| User role | HRManager |
| Type | Functional |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | As in the steps |
| Requirements | REQ-HR-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Add "Physiotherapy", then again. | Saved, then refused as in use. |
| 2 | Deactivate it. | No longer offered for employees. |

<a id="hr-003"></a>
#### HR-003 · Approve a doctor's leave

| Field | |
| --- | --- |
| Module | Human resources |
| User role | HRManager |
| Type | Approval |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). qa.doctor has two appointments next Tuesday. |
| Test data | As in the steps |
| Requirements | REQ-HR-02, REQ-SCH-02 |
| Related cases | INT-14 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Request Annual leave for that Tuesday. | Pending. |
| 2 | Approve it. | Approved; the two affected appointments are shown. |
| 3 | As reception book qa.doctor that day. | "The doctor is on leave." |
| 4 | Cancel the leave. | The day can be booked again. |

<a id="hr-004"></a>
#### HR-004 · Refuse wrong leave

| Field | |
| --- | --- |
| Module | Human resources |
| User role | HRManager |
| Type | Negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | End before start; overlap with approved leave; leave of qa.hr reviewed by qa.hr |
| Requirements | REQ-HR-02, REQ-HR-03 |
| Related cases | HR-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Save each. | Refused. |
| 2 | Approve a leave that was rejected. | Refused: only Pending can be decided. |

<a id="hr-005"></a>
#### HR-005 · Employee status follows leave

| Field | |
| --- | --- |
| Module | Human resources |
| User role | HRManager |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). Leave approved for next month. |
| Test data | As in the steps |
| Requirements | REQ-HR-03 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open the employee today. | Active. |
| 2 | Open on the first day of the leave. | OnLeave; after the last day Active again. |
| 3 | Cancel an approved leave that is running. | Active. |

<a id="hr-006"></a>
#### HR-006 · A member of staff leaves

| Field | |
| --- | --- |
| Module | Human resources |
| User role | HRManager, Admin |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager), qa.admin (Admin). qa.nurse2 is active and signed in. |
| Test data | As in the steps |
| Requirements | REQ-HR-01, REQ-ADM-02 |
| Related cases | SEC-06 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | As HR choose Terminate. | Status Terminated. |
| 2 | As qa.nurse2 open /patients and sign in again. | Access has ended. If the account is still active, HR must know that an Admin has to deactivate it. |

<a id="hr-007"></a>
#### HR-007 · Shifts, rosters and leave balances

| Field | |
| --- | --- |
| Module | Human resources |
| User role | HRManager |
| Type | Gap |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.hr (HRManager). |
| Test data | As in the steps |
| Requirements | REQ-HR-04 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look for a duty roster of nurses and a leave balance. | None exists; only doctors have hours. Record for REQ-HR-04. |


### Accounts

<a id="adm-001"></a>
#### ADM-001 · Create an account for each role

| Field | |
| --- | --- |
| Module | Administration |
| User role | Admin |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-ADM-01 |
| Related cases | HR-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | In Add account create one for each of the ten roles. | Saved; each user signs in and sees only their own menu. |
| 2 | Use a short password, the username inside the password, an existing username in other letters, an unknown role (API). | Each is refused with a message. |

<a id="adm-002"></a>
#### ADM-002 · Deactivate and activate

| Field | |
| --- | --- |
| Module | Administration |
| User role | Admin |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). qa.nurse2 is signed in. |
| Test data | As in the steps |
| Requirements | REQ-ADM-02 |
| Related cases | SEC-06 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Deactivate the account. | The user's next click leads to the sign-in page, and signing in fails. |
| 2 | Activate it. | Signing in works; earlier records still show the name. |
| 3 | Deactivate the only active Admin. | "This is the only active administrator, so it cannot be deactivated." |

<a id="adm-003"></a>
#### ADM-003 · Help a user who is locked out

| Field | |
| --- | --- |
| Module | Administration |
| User role | Admin |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-ADM-01 |
| Related cases | SEC-03 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Choose Email a link, or Create a link to hand over. | The user sets a new password with it once. |
| 2 | Use the link a second time. | Refused. |
| 3 | Remove the authenticator app. | The user signs in with the password only and can set it up again. |

<a id="adm-004"></a>
#### ADM-004 · Sign a user out everywhere

| Field | |
| --- | --- |
| Module | Administration |
| User role | Admin |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). qa.doctor is signed in on two devices. |
| Test data | As in the steps |
| Requirements | REQ-ADM-01, REQ-SEC-04 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Choose Sign out everywhere. | Both devices need a new sign-in at the next click. |

<a id="adm-005"></a>
#### ADM-005 · Change a role

| Field | |
| --- | --- |
| Module | Administration |
| User role | Admin |
| Type | Gap |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). A nurse becomes a receptionist. |
| Test data | As in the steps |
| Requirements | REQ-ADM-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look for a change of the role in the profile and account pages. | None exists. A new account is needed; the rule for the old account is agreed (Q-02). |


### Settings

<a id="cfg-001"></a>
#### CFG-001 · Hospital details on documents

| Field | |
| --- | --- |
| Module | Configuration |
| User role | Admin |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | Name, address, phone, logo PNG of 300 KB, currency, foot text |
| Requirements | REQ-CFG-01, REQ-DOC-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Save the details. | Shown on the sign-in page and on every printed document. |
| 2 | Upload a 600 KB logo, a GIF, and a text file named .png. | Each is refused; the logo stays. |

<a id="cfg-002"></a>
#### CFG-002 · Appointment rules for the portal

| Field | |
| --- | --- |
| Module | Configuration |
| User role | Admin |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | Length 30, horizon 60 days, notice 24 hours |
| Requirements | REQ-CFG-01 |
| Related cases | POR-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Save. | The portal offers no time beyond 60 days and refuses cancelling 23 hours before. |
| 2 | Save 0 minutes and 731 days. | Refused. |

<a id="cfg-003"></a>
#### CFG-003 · Two Admins change the settings

| Field | |
| --- | --- |
| Module | Configuration |
| User role | Admin |
| Type | Concurrency |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). The settings are open in two browsers. |
| Test data | As in the steps |
| Requirements | REQ-CFG-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Save a change in each. | The second sees "Someone else changed the … in the meantime."; the first change stays. |

<a id="cfg-004"></a>
#### CFG-004 · Time zone

| Field | |
| --- | --- |
| Module | Configuration |
| User role | Admin |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). Appointments and payments exist. |
| Test data | As in the steps |
| Requirements | REQ-CFG-01 |
| Related cases | DAT-14 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Change the time zone to one two hours away. | Times on pages move by two hours; no stored record changes; the day of reports follows the zone. Do this only in a test system. |

<a id="cfg-005"></a>
#### CFG-005 · Currency after money was recorded

| Field | |
| --- | --- |
| Module | Configuration |
| User role | Admin |
| Type | Functional |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). At least one invoice exists. |
| Test data | As in the steps |
| Requirements | REQ-CFG-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Change the currency. | Locked, or a confirmation explains that amounts are not converted. |


### Notifications and messages

<a id="msg-001"></a>
#### MSG-001 · In-app notices reach the right role

| Field | |
| --- | --- |
| Module | Notifications |
| User role | Admin, Pharmacist, Doctor |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin), qa.pharm (Pharmacist), qa.doctor (Doctor). |
| Test data | As in the steps |
| Requirements | REQ-MSG-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Cause a stock shortage, a decided refund and an approved doctor's leave. | The pharmacist, the requester and the doctor each get their notice; other roles do not. |
| 2 | Mark one as read, then all. | The counter follows. |
| 3 | Switch a kind off under preferences and cause it again. | No new notice. |

<a id="msg-002"></a>
#### MSG-002 · Appointment reminder

| Field | |
| --- | --- |
| Module | Notifications |
| User role | Admin |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). Email is configured with a test mailbox; reminder 24 hours before. |
| Test data | As in the steps |
| Requirements | REQ-MSG-01, REQ-MSG-02 |
| Related cases | APT-006 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Book TP-02 in 25 hours and wait until 24 hours before. | One email in the hospital's language and time zone, without clinical details. |
| 2 | Move the appointment. | A reminder for the new time; none for the old. |

<a id="msg-003"></a>
#### MSG-003 · The mail server is down

| Field | |
| --- | --- |
| Module | Notifications |
| User role | Admin |
| Type | Recovery |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-MSG-02 |
| Related cases | NFR-19 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Stop the test mail server and cause a message. | Booking still works; the message is Waiting and is tried again. |
| 2 | Start it. | The message is sent once. |
| 3 | Let another reach Failed. | It is listed; Try again sends it, Set aside removes it from the list. |

<a id="msg-004"></a>
#### MSG-004 · Message texts and opt-out

| Field | |
| --- | --- |
| Module | Notifications |
| User role | Admin |
| Type | Functional |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-MSG-01 |
| Related cases | PAT-016 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Save a text with {hospital}, {date} and {time}. | The next message has the values. |
| 2 | Save one with {diagnosis}. | Refused as unknown. |
| 3 | Cause a message for a patient who opted out. | Marked as not needed, not sent. |

<a id="msg-005"></a>
#### MSG-005 · Length of texts

| Field | |
| --- | --- |
| Module | Notifications |
| User role | Admin |
| Type | Boundary |
| Priority | Low |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | Subject 150 and 151, email 2000 and 2001, SMS 300 and 301 characters |
| Requirements | REQ-MSG-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Save each. | The first of each pair is saved, the second refused. |


### Patient portal

<a id="por-001"></a>
#### POR-001 · Sign up and link to the record

| Field | |
| --- | --- |
| Module | Patient portal |
| User role | Patient, Receptionist |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient), qa.reception (Receptionist). TP-01 exists; no account. |
| Test data | As in the steps |
| Requirements | REQ-POR-01 |
| Related cases | SEC-09 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Create a patient account at /auth/sign-up. | Signed in; no health data; the page asks for the link. |
| 2 | Send the request with name, birth date and phone. | Pending. |
| 3 | As reception open Portal Requests, review, choose TP-01 and Link account. | Approved; the patient gets a notice and sees the own appointments. |

<a id="por-002"></a>
#### POR-002 · Wrong or unclear request

| Field | |
| --- | --- |
| Module | Patient portal |
| User role | Receptionist |
| Type | Negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). A request with a birth date that does not match TP-02. |
| Test data | As in the steps |
| Requirements | REQ-POR-01 |
| Related cases | POR-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open Review. | The difference is visible. |
| 2 | Decline without, then with a reason. | First refused; then the patient sees the reason and can correct it. |
| 3 | Try to link an account to TP-11, who already has one. | Refused. |
| 4 | As admin remove a link. | The patient sees no data at the next click. |

<a id="por-003"></a>
#### POR-003 · Book, move and cancel online

| Field | |
| --- | --- |
| Module | Patient portal |
| User role | Patient |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). Notice 2 hours; qa.doctor has free slots. |
| Test data | As in the steps |
| Requirements | REQ-POR-03 |
| Related cases | INT-01 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Book tomorrow 10:00. | Shown under My Appointments and on the reception's list. |
| 2 | Reschedule to 11:00. | 10:00 is free again. |
| 3 | Cancel. | Cancelled on both sides. |
| 4 | Try to cancel one that starts in 1 hour. | "This appointment can no longer be changed online…" |

<a id="por-004"></a>
#### POR-004 · A patient sees only the own data

| Field | |
| --- | --- |
| Module | Patient portal |
| User role | Patient |
| Type | Security |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). TP-11 and TP-12 both have appointments and prescriptions. |
| Test data | As in the steps |
| Requirements | REQ-POR-02 |
| Related cases | SEC-09 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | As qa.patient open every portal page. | Only TP-11's records. |
| 2 | Cancel and move an appointment of TP-12 by its id (API). | 404 each time; it is unchanged. |

<a id="por-005"></a>
#### POR-005 · Change the own profile

| Field | |
| --- | --- |
| Module | Patient portal |
| User role | Patient |
| Type | Functional |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). |
| Test data | As in the steps |
| Requirements | REQ-POR-02 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Change phone, address and emergency contact. | Saved; reception sees them. |
| 2 | Look for name, birth date, MRN and allergies. | They cannot be changed here. |

<a id="por-006"></a>
#### POR-006 · Results and invoices in the portal

| Field | |
| --- | --- |
| Module | Patient portal |
| User role | Patient |
| Type | Gap |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). TP-11 has a reviewed result and an open invoice. |
| Test data | As in the steps |
| Requirements | REQ-POR-04 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look for them. | Neither is shown. Confirm that this is wanted (Q-12). |


### Reports

<a id="rep-001"></a>
#### REP-001 · Dashboard figures

| Field | |
| --- | --- |
| Module | Reports |
| User role | Admin |
| Type | Data integrity |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). Counted test data. |
| Test data | As in the steps |
| Requirements | REQ-REP-01 |
| Related cases | DAT-13 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Compare patients, appointments today, occupied beds, open balance and low stock with the lists. | Each number equals its list. |
| 2 | Admit one patient and take one payment, then refresh. | Beds +1; balance lower by the payment. |

<a id="rep-002"></a>
#### REP-002 · Patient and appointment reports

| Field | |
| --- | --- |
| Module | Reports |
| User role | Admin, Doctor |
| Type | Data integrity |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin), qa.doctor (Doctor). |
| Test data | As in the steps |
| Requirements | REQ-REP-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Compare new patients per month and appointments per status with the lists. | Equal, by the hospital's time zone. Check whether cancelled visits count, and that the page says so. |

<a id="rep-003"></a>
#### REP-003 · Revenue report against payments

| Field | |
| --- | --- |
| Module | Reports |
| User role | AccountsManager |
| Type | Data integrity |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). Payments 100, 40, 60; refund 30; reversal 40. |
| Test data | As in the steps |
| Requirements | REQ-REP-01, REQ-FIN-05 |
| Related cases | FIN-009 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open /reports/revenue and Collections for the same month. | 130.00 on both, with the same split by method. |
| 2 | Void an unpaid invoice. | The open balance falls; the revenue does not change. |

<a id="rep-004"></a>
#### REP-004 · Occupancy report

| Field | |
| --- | --- |
| Module | Reports |
| User role | Admin |
| Type | Data integrity |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). W-01 has 7 beds, 1 occupied, 1 out of service. |
| Test data | As in the steps |
| Requirements | REQ-REP-01 |
| Related cases | WRD-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open /reports/occupancy. | The numbers match the ward page. Write down whether beds out of service count. |

<a id="rep-005"></a>
#### REP-005 · Stock report

| Field | |
| --- | --- |
| Module | Reports |
| User role | Pharmacist, Admin |
| Type | Data integrity |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist), qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-REP-01, REQ-INV-03 |
| Related cases | INV-006 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Compare the low-stock list with the items. | The same items and quantities. Exactly at the level counts as low. |

<a id="rep-006"></a>
#### REP-006 · Predictions

| Field | |
| --- | --- |
| Module | Reports |
| User role | Doctor, Admin |
| Type | Functional |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor), qa.admin (Admin). Patient aged 70 with 3 diagnoses, an encounter 10 days ago and 2 prescriptions. |
| Test data | As in the steps |
| Requirements | REQ-REP-02 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open Readmission. | Score 80 (20 + 20 + 30 + 10), described as an estimate, not a diagnosis. |
| 2 | As nurse open /predictive. | Forbidden page. |

<a id="rep-007"></a>
#### REP-007 · Export and clinical statistics

| Field | |
| --- | --- |
| Module | Reports |
| User role | AccountsManager |
| Type | Gap |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | As in the steps |
| Requirements | REQ-REP-03 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look for a CSV or Excel export and a report by diagnosis. | None exists; pages can be printed. Record for REQ-REP-03. |


### Quality and incidents

<a id="qua-001"></a>
#### QUA-001 · Report and follow an incident

| Field | |
| --- | --- |
| Module | Quality |
| User role | Nurse |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | "Fall in ward W-01", AdverseEvent, Moderate |
| Requirements | REQ-QUA-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Submit the report. | Open, with the nurse as reporter. |
| 2 | Resolve and close it. | Resolved, Closed. |
| 3 | Resolve it again. | Refused. |

<a id="qua-002"></a>
#### QUA-002 · Refuse wrong incident data

| Field | |
| --- | --- |
| Module | Quality |
| User role | Nurse |
| Type | Negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | Empty title; severity "Zzz"; another user as reporter; start an investigation on a Closed one |
| Requirements | REQ-QUA-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send each through the API. | Refused; the reporter is always the signed-in user. |

<a id="qua-003"></a>
#### QUA-003 · Patient feedback ratings

| Field | |
| --- | --- |
| Module | Quality |
| User role | Nurse |
| Type | Boundary |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | Overall 0, 1, 5, 6; staff rating 99 |
| Requirements | REQ-QUA-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Submit each. | 1 and 5 are saved, the others refused. |


### Facilities

<a id="fac-001"></a>
#### FAC-001 · Broken equipment

| Field | |
| --- | --- |
| Module | Facilities |
| User role | Admin, Nurse |
| Type | Functional |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin), qa.nurse (Nurse). XR-1 is Active. |
| Test data | As in the steps |
| Requirements | REQ-FAC-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | As nurse submit a maintenance request for XR-1. | Open; set XR-1 to UnderMaintenance. |
| 2 | Resolve; as nurse close it. | Resolving works; closing is refused. |
| 3 | As admin close it and set XR-1 to Active. | Closed; Active. |

<a id="fac-002"></a>
#### FAC-002 · Rooms

| Field | |
| --- | --- |
| Module | Facilities |
| User role | Admin |
| Type | Functional |
| Priority | Low |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-FAC-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Add room R-9, then again. | Saved, then refused with a readable message. |
| 2 | Submit a request without a room or equipment. | Refused. |


### Audit log

<a id="aud-001"></a>
#### AUD-001 · Find who changed a record

| Field | |
| --- | --- |
| Module | Audit |
| User role | Admin |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). qa.reception changed TP-02's phone today. |
| Test data | As in the steps |
| Requirements | REQ-AUD-01 |
| Related cases | SEC-12 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Filter on Patient, Updated, the user and today. | The entry with time and old and new value. |
| 2 | Compare with what others did in the same minute. | Each action has the right user. |

<a id="aud-002"></a>
#### AUD-002 · The log cannot be changed

| Field | |
| --- | --- |
| Module | Audit |
| User role | Admin |
| Type | Security |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-AUD-01, REQ-AUD-02 |
| Related cases | SEC-12 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look for edit and delete; send PUT and DELETE to /api/audit-entries. | Not possible. |
| 2 | Send POST /api/audit-entries. | Refused, or the entry is marked as made by hand. |
