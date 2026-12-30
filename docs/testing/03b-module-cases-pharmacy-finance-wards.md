# Module cases: pharmacy, money and wards (section 6, part 2 of 3)

[Contents](README.md)

## 6. Module-based functional test cases, continued

### Pharmacy

<a id="pha-001"></a>
#### PHA-001 · Prescribe from the consultation

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Doctor |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | TP-02, M-01, 1 tablet, three times a day, 5 days, "After food" |
| Requirements | REQ-PHA-01 |
| Related cases | E2E-07 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Choose Prescribe. | Active prescription signed by qa.doctor. |
| 2 | As pharmacist open /prescriptions/queue. | It is listed with all details. |

<a id="pha-002"></a>
#### PHA-002 · Dispense, earliest expiry first

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Pharmacist |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). ST-01 has P1 20 and P2 100. RX-01 needs 30 for this test. |
| Test data | As in the steps |
| Requirements | REQ-PHA-02 |
| Related cases | PHA-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open RX-01 and choose Dispense. | The page shows stock and batches, with the earliest expiry first. |
| 2 | Dispense 30. | Dispensed; P1 is 0, P2 is 90, stock 90. |
| 3 | Open the item's transactions. | Out for 20 and 10, linked to the prescription and to qa.pharm. |
| 4 | As accounts open the draft. | 30 × 0.50 = 15.00. |

<a id="pha-003"></a>
#### PHA-003 · Dispense only once

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Pharmacist |
| Type | Negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). RX-02 is Dispensed. |
| Test data | As in the steps |
| Requirements | REQ-PHA-05 |
| Related cases | NEG-05 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open its old dispense page and submit again. | "Cannot dispense a prescription with status 'Dispensed'."; stock and invoice unchanged. |
| 2 | As doctor cancel RX-02. | Refused. |

<a id="pha-004"></a>
#### PHA-004 · Expired stock is never given out

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Pharmacist |
| Type | Negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). Prescription for M-05; ST-05 has only the expired batch C1. |
| Test data | As in the steps |
| Requirements | REQ-PHA-03 |
| Related cases | PHA-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open Dispense. | C1 is not offered as usable stock. |
| 2 | Send the request with batch C1 (API). | "That batch has expired. Choose another one."; stock unchanged. |

<a id="pha-005"></a>
#### PHA-005 · Dispense more than the records show

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Pharmacist |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). ST-01 shows 15 tablets; 20 are on the shelf; the prescription needs 20. |
| Test data | As in the steps |
| Requirements | REQ-PHA-04 |
| Related cases | INV-008 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Dispense 20 without a reason. | "The records show 15 … 5 too few. Enter a reason to dispense anyway." |
| 2 | Enter "20 counted on the shelf". | Dispensed; stock is 0, never below; a shortage of 5 is on /inventory/checks and the pharmacist gets a notice. |

<a id="pha-006"></a>
#### PHA-006 · Quantity limits

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Pharmacist |
| Type | Negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | 0, -1, empty, 1.5 |
| Requirements | REQ-PHA-02 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Dispense 0, then -1, then an empty field. | "Enter how much is dispensed." or the field's own message; nothing is dispensed. |
| 2 | Enter 1.5. | Refused: whole units only. |
| 3 | Check stock and prescription. | Unchanged, Active. |

<a id="pha-007"></a>
#### PHA-007 · Medication without a stock item

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Pharmacist |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). Prescription for M-06. |
| Test data | As in the steps |
| Requirements | REQ-PHA-02 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Dispense 10. | Dispensed; no stock transaction; the page says that the medication is not linked to stock. |
| 2 | Link M-06 to a new item in Medications, Stock. | The next dispensing changes that item. |

<a id="pha-008"></a>
#### PHA-008 · Cancel a prescription

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Doctor |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). Active RX-01. |
| Test data | As in the steps |
| Requirements | REQ-PHA-05 |
| Related cases | INP-006 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Cancel it. | Cancelled; gone from the pharmacy queue. |
| 2 | Cancel it a second time from an older page. | A message that it is already cancelled. |
| 3 | As pharmacist submit an open dispense page. | Refused. |
| 4 | For an inpatient's prescription, open the medication round. | No further doses are due. |

<a id="pha-009"></a>
#### PHA-009 · Stock covers only part of the prescription

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Pharmacist |
| Type | Gap |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). RX needs 20, the shelf has 12. |
| Test data | As in the steps |
| Requirements | REQ-PHA-07 |
| Related cases | PHA-005 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Dispense 12. | The prescription becomes Dispensed and cannot be continued. Record this: partial dispensing does not exist. |
| 2 | Agree on the rule for the remaining 8 (new prescription). | Written down (Q-06). |

<a id="pha-010"></a>
#### PHA-010 · Substitution and return

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Pharmacist |
| Type | Gap |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). |
| Test data | As in the steps |
| Requirements | REQ-PHA-07 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look for a way to give another brand and to take medication back. | None in the prescription. A substitution needs a new prescription; a return is only possible as a stock correction, without a credit to the patient. Record for Q-06. |

<a id="pha-011"></a>
#### PHA-011 · Allergy to the prescribed medication

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Doctor, Pharmacist |
| Type | Gap |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor), qa.pharm (Pharmacist). TP-10 has "Penicillin - rash". |
| Test data | M-02 Amoxicillin |
| Requirements | REQ-PHA-06 |
| Related cases | PAT-009 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | As doctor prescribe M-02 for TP-10. | Recommended: a warning that must be confirmed. Record the actual result. |
| 2 | As pharmacist open the dispense page. | The allergy is visible before dispensing. A safe manual check is agreed until REQ-PHA-06 is decided. |

<a id="pha-012"></a>
#### PHA-012 · Controlled substance

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Pharmacist |
| Type | Gap |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.pharm (Pharmacist). M-03 is marked as Controlled. |
| Test data | As in the steps |
| Requirements | REQ-PHA-08 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Dispense 1 of M-03. | The controlled mark is visible; stock falls by one. |
| 2 | Look for a second signature and register. | None exists. The paper register stays compulsory until REQ-PHA-08 is decided. |

<a id="pha-013"></a>
#### PHA-013 · Maintain medications

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Doctor, Admin |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor), qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-CFG-02 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | As doctor add "Ibuprofen 400 mg tablet". | Saved and offered when prescribing. |
| 2 | As admin deactivate M-07. | No longer offered; old prescriptions still show it. |
| 3 | As doctor send PUT with isActive false for M-01 (API). | Refused or ignored; M-01 stays active. |

<a id="pha-014"></a>
#### PHA-014 · Refuse unsafe prescription data

| Field | |
| --- | --- |
| Module | Pharmacy |
| User role | Doctor |
| Type | Negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | RX-04; M-07; an encounter of TP-02 with patient TP-08 |
| Requirements | REQ-PHA-01, REQ-ENC-06 |
| Related cases | INT-04 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Submit RX-04. | Dose and days are refused. |
| 2 | Send M-07 and the mixed patient through the API. | 400 each; nothing in the pharmacy queue. |


### Billing

<a id="bil-001"></a>
#### BIL-001 · Create, fill and issue an invoice

| Field | |
| --- | --- |
| Module | Billing |
| User role | AccountsManager |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | TP-08; CONS-OUT × 1, LAB-GLU × 2; discount 5.00; tax 0 |
| Requirements | REQ-BIL-01 |
| Related cases | E2E-01 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Create the invoice. | Draft with its own number. |
| 2 | Add both lines and the discount. | 50 + 20 - 5 = 65.00. |
| 3 | Choose Issue. | Issued; the lines can no longer be changed. |

<a id="bil-002"></a>
#### BIL-002 · Refuse an invoice that cannot be issued

| Field | |
| --- | --- |
| Module | Billing |
| User role | AccountsManager |
| Type | Negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | As in the steps |
| Requirements | REQ-BIL-01 |
| Related cases | BIL-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Issue a draft without lines. | "Cannot issue an invoice with no line items." |
| 2 | Give a 50.00 draft a discount of 60.00. | Refused at saving or at the latest when issuing. |
| 3 | Add the inactive item OLD-01 (API). | Refused. |

<a id="bil-003"></a>
#### BIL-003 · Part payment and full payment

| Field | |
| --- | --- |
| Module | Billing |
| User role | AccountsManager |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). INV-B Issued, 100.00. |
| Test data | As in the steps |
| Requirements | REQ-BIL-02, REQ-BIL-03 |
| Related cases | BIL-004 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Record 40.00 Cash. | PartiallyPaid, balance 60.00. |
| 2 | Record 60.00 MobileMoney with reference MM-1. | Paid, balance 0.00. |
| 3 | Open both receipts. | Each has its own amount, method, reference, cashier and the balance after it. |

<a id="bil-004"></a>
#### BIL-004 · Refuse wrong payments

| Field | |
| --- | --- |
| Module | Billing |
| User role | AccountsManager |
| Type | Boundary |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). INV-C has a balance of 40.00. |
| Test data | 0; -5; 10.005; 40.01; method "Cheque"; payment on the draft INV-A |
| Requirements | REQ-BIL-03 |
| Related cases | NEG-06 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Submit each. | A message for each (above zero, two decimals, "Only 40.00 is still to be paid…", method from the list, not on a draft). |
| 2 | Submit 40.00. | Paid. |

<a id="bil-005"></a>
#### BIL-005 · Print a receipt again

| Field | |
| --- | --- |
| Module | Billing |
| User role | AccountsManager |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). INV-D is Paid. |
| Test data | As in the steps |
| Requirements | REQ-BIL-04, REQ-DOC-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open the receipt twice and print it. | The same number and data both times; no new payment. |

<a id="bil-006"></a>
#### BIL-006 · Void an invoice

| Field | |
| --- | --- |
| Module | Billing |
| User role | AccountsManager |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). One Issued without payments, INV-C with a payment, INV-E with a claim. |
| Test data | As in the steps |
| Requirements | REQ-BIL-07 |
| Related cases | FIN-005 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Void the first. | Voided; it no longer counts as open. |
| 2 | Void INV-C. | Refused: it has payments. |
| 3 | Void INV-E. | Refused, or a clear rule for the claim. |

<a id="bil-007"></a>
#### BIL-007 · Automatic charges arrive once

| Field | |
| --- | --- |
| Module | Billing |
| User role | AccountsManager |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). A visit with consultation, FBC, XRay and 30 tablets of M-01, all priced. |
| Test data | As in the steps |
| Requirements | REQ-BIL-05 |
| Related cases | INT-06 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open the visit's draft. | Four lines: 50.00, 20.00, 80.00, 15.00; total 165.00. |
| 2 | Refresh and repeat each clinical page. | No second line. |

<a id="bil-008"></a>
#### BIL-008 · Decide on unpriced services

| Field | |
| --- | --- |
| Module | Billing |
| User role | AccountsManager |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). CT (no price) was requested. |
| Test data | As in the steps |
| Requirements | REQ-BIL-05 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open /billing/unbilled. | The CT is listed with patient and date. |
| 2 | Admin sets a price; choose Add to draft. | A line is added and the entry leaves the list. |
| 3 | Dismiss another entry. | It leaves the list without a line; the audit shows who did it. |

<a id="bil-009"></a>
#### BIL-009 · Service cancelled after the invoice was issued

| Field | |
| --- | --- |
| Module | Billing |
| User role | AccountsManager, Doctor |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager), qa.doctor (Doctor). The visit's invoice with FBC is Issued; the sample was not taken. |
| Test data | As in the steps |
| Requirements | REQ-BIL-06 |
| Related cases | FIN-006 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | As doctor cancel the order. | Cancelled. |
| 2 | As accounts open /billing/unbilled. | The entry asks for a credit note. |
| 3 | Create the credit note for the line and have it approved. | The balance falls by 20.00. |

<a id="bil-010"></a>
#### BIL-010 · Reception's part in billing

| Field | |
| --- | --- |
| Module | Billing |
| User role | Receptionist |
| Type | Permission |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | As in the steps |
| Requirements | REQ-BIL-01 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Create an invoice for TP-08. | Draft. |
| 2 | Look for Issue, Void and Record payment, and send them through the API. | Not offered; 403. |

<a id="bil-011"></a>
#### BIL-011 · Maintain charge items and automatic prices

| Field | |
| --- | --- |
| Module | Billing |
| User role | Admin |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | CONS-NEW 60.00; CONS-NEW again; price -5 |
| Requirements | REQ-CFG-02, REQ-BIL-05 |
| Related cases | INT-06 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Add the item, then the same code, then the negative price. | Saved; refused as in use; refused. |
| 2 | Set it for Outpatient consultation. | New visits cost 60.00; drafts and issued invoices of before keep 50.00. |

<a id="bil-012"></a>
#### BIL-012 · Deposits, waivers and discount approval

| Field | |
| --- | --- |
| Module | Billing |
| User role | AccountsManager |
| Type | Gap |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). Draft of 100.00. |
| Test data | As in the steps |
| Requirements | REQ-BIL-08 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look for a deposit without an invoice. | None exists. |
| 2 | Give a 100 % discount and issue. | Record whether approval is asked and which state the invoice has (Q-08). |


### Refunds, credit notes, shifts and finance reports

<a id="fin-001"></a>
#### FIN-001 · Refund with approval

| Field | |
| --- | --- |
| Module | Finance |
| User role | AccountsManager |
| Type | Approval |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). INV-D paid 100.00; an open shift. |
| Test data | As in the steps |
| Requirements | REQ-FIN-01, REQ-FIN-02 |
| Related cases | E2E-11 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | As qa.accounts choose Refund on the payment, 30.00, "Service not given". | Requested with a number; the invoice is unchanged. |
| 2 | As qa.admin approve. | Approved; the requester gets a notice. |
| 3 | As qa.accounts2 record "The money went back", cash. | Returned; paid 70.00, the original payment is unchanged. |
| 4 | Print the refund. | Number, invoice, amount and both people. |

<a id="fin-002"></a>
#### FIN-002 · Nobody approves alone

| Field | |
| --- | --- |
| Module | Finance |
| User role | AccountsManager, Admin |
| Type | Approval |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager), qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-FIN-02 |
| Related cases | NEG-14 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | As qa.accounts request and try to approve a refund. | Refused: only an administrator can approve. |
| 2 | As qa.admin request a refund and approve it. | "Someone else has to approve what you asked for." |
| 3 | As qa.admin2 approve it. | Approved. |
| 4 | As the person who took the cash, return it. | Refused. |

<a id="fin-003"></a>
#### FIN-003 · Decline and withdraw

| Field | |
| --- | --- |
| Module | Finance |
| User role | Admin, AccountsManager |
| Type | Approval |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin), qa.accounts (AccountsManager). Two requests by qa.accounts. |
| Test data | As in the steps |
| Requirements | REQ-FIN-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Decline the first without a note, then with "Service was given". | First refused, then Declined; the requester sees the note. |
| 2 | As qa.accounts withdraw the second. | Withdrawn; nothing changes on the invoices. |
| 3 | As qa.accounts2 withdraw a request of qa.accounts. | Refused. |

<a id="fin-004"></a>
#### FIN-004 · Reverse a payment recorded by mistake

| Field | |
| --- | --- |
| Module | Finance |
| User role | AccountsManager |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). 60.00 was recorded on the wrong invoice. |
| Test data | As in the steps |
| Requirements | REQ-FIN-01 |
| Related cases | NEG-15 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Choose Reverse on the payment and have it approved. | The whole payment no longer counts; the invoice is Issued or PartiallyPaid again. |
| 2 | Look for a part reversal. | Not possible. |

<a id="fin-005"></a>
#### FIN-005 · The refund could not be given back

| Field | |
| --- | --- |
| Module | Finance |
| User role | AccountsManager |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). Approved bank refund. |
| Test data | As in the steps |
| Requirements | REQ-FIN-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Record that the transfer failed, without a reason. | Refused. |
| 2 | Record it with "Account closed". | Failed; the refund no longer waits. |
| 3 | Open the invoice. | The payment counts again in full. |
| 4 | Ask for a new refund. | Possible. |

<a id="fin-006"></a>
#### FIN-006 · Credit note

| Field | |
| --- | --- |
| Module | Finance |
| User role | AccountsManager |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). INV-B Issued, 100.00, lines 50 + 50. |
| Test data | As in the steps |
| Requirements | REQ-FIN-03 |
| Related cases | BIL-009 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Ask for a credit of 20.00 on the first line, cause Incorrect charge. | Requested. |
| 2 | As admin approve. | Balance 80.00; the invoice lines are unchanged. |
| 3 | Ask for 31.00 more on the same line. | Refused: 30.00 is left. |

<a id="fin-007"></a>
#### FIN-007 · Open and close a cashier shift

| Field | |
| --- | --- |
| Module | Finance |
| User role | AccountsManager |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | Opening cash 100.00; cash payments 40.00 and 60.00; card 50.00; cash refund 10.00 |
| Requirements | REQ-FIN-04 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open the shift, then open a second one. | The first opens; the second is refused. |
| 2 | Record the payments and the refund. | Expected cash 190.00; card is listed on its own. |
| 3 | Close with 180.00 counted. | "The drawer should hold 190.00, so 10.00 is missing. Count again, or explain the difference." |
| 4 | Explain and close. | Closed with a variance of -10.00. |

<a id="fin-008"></a>
#### FIN-008 · Review a shift

| Field | |
| --- | --- |
| Module | Finance |
| User role | AccountsManager |
| Type | Approval |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | As in the steps |
| Requirements | REQ-FIN-04 |
| Related cases | FIN-007 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | As qa.accounts review the own shift. | "Someone else has to review your shift." |
| 2 | As qa.accounts2 review it. | Reviewed with name and time; it cannot be reviewed again. |

<a id="fin-009"></a>
#### FIN-009 · Reconcile a day

| Field | |
| --- | --- |
| Module | Finance |
| User role | AccountsManager |
| Type | Data integrity |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). A day with FIN-001, FIN-006 and FIN-007. |
| Test data | As in the steps |
| Requirements | REQ-FIN-05 |
| Related cases | REP-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open the reports Collections, Corrections, Shifts, Revenue and Balances for the day. | Received less refunded and reversed equals the sum of the payments for each method; shift totals agree. |
| 2 | Open the check. | No disagreements. |

<a id="fin-010"></a>
#### FIN-010 · Report periods

| Field | |
| --- | --- |
| Module | Finance |
| User role | AccountsManager |
| Type | Boundary |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | 366 days; last day before first; one day; a payment at 23:59 and one at 00:01 |
| Requirements | REQ-FIN-05 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open each period. | "Choose at most a year."; "The last day is before the first."; each payment is in the day of the hospital's time zone. |

<a id="fin-011"></a>
#### FIN-011 · Change finance rules

| Field | |
| --- | --- |
| Module | Finance |
| User role | Admin |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | Approval by accounts up to 50.00; cash only in an open shift; remove method Card while adding "Voucher" |
| Requirements | REQ-CFG-01, REQ-FIN-02 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Save the limit. | qa.accounts2 can approve 50.00 of qa.accounts and not 50.01. |
| 2 | Switch on that cash needs an open shift, then take cash without one. | Refused; accepted after opening a shift. |
| 3 | Save the methods. | New payments offer Voucher and not Card; old card payments stay in reports. |
| 4 | Save an empty list. | Refused. |


### Medical aid and insurance

<a id="ins-001"></a>
#### INS-001 · Record cover for a patient

| Field | |
| --- | --- |
| Module | Insurance |
| User role | AccountsManager |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | TP-06, IP-01, POL-6001, valid one year, primary |
| Requirements | REQ-INS-01 |
| Related cases | E2E-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | In the patient's coverage choose Add Coverage. | Listed as primary. |
| 2 | Add POL-6002 as primary. | Only the new one is primary. |
| 3 | Look for IP-02. | Not offered. |

<a id="ins-002"></a>
#### INS-002 · Claim approved and paid

| Field | |
| --- | --- |
| Module | Insurance |
| User role | AccountsManager |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). INV-E, 150.00, Issued. |
| Test data | As in the steps |
| Requirements | REQ-INS-02, REQ-INS-03 |
| Related cases | INS-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | File a claim with POL-6001 and number CLM-1. | Pending. |
| 2 | Set Submitted, then Approved with 120.00, then Paid. | Each state is saved; Approved without an amount is refused. |
| 3 | Record a payment of 120.00, method Insurance, reference CLM-1. | PartiallyPaid, balance 30.00. |
| 4 | Record 30.00 cash. | Paid. |

<a id="ins-003"></a>
#### INS-003 · Rejected claim and new submission

| Field | |
| --- | --- |
| Module | Insurance |
| User role | AccountsManager |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | As in the steps |
| Requirements | REQ-INS-03 |
| Related cases | INS-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Set the claim Rejected without a reason, then with "Not covered". | First refused, then saved. |
| 2 | File a new claim with number CLM-1R after correcting the data. | Both are visible, the rejected one with its reason. Confirm the rule for resubmission (Q-09). |

<a id="ins-004"></a>
#### INS-004 · Refuse wrong claims

| Field | |
| --- | --- |
| Module | Insurance |
| User role | AccountsManager |
| Type | Negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | Draft INV-A; policy of TP-07 for TP-06; POL-7001 (expired); amount 9999 on 150.00; number CLM-1 again; a second open claim |
| Requirements | REQ-INS-02, REQ-INS-04 |
| Related cases | INS-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Submit each. | Each is refused with a readable reason. |
| 2 | Move a Rejected claim to Paid. | Refused. |

<a id="ins-005"></a>
#### INS-005 · Remove cover

| Field | |
| --- | --- |
| Module | Insurance |
| User role | AccountsManager |
| Type | Negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). POL-6002 without claims, POL-6001 with a claim. |
| Test data | As in the steps |
| Requirements | REQ-INS-01 |
| Related cases | DAT-05 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Remove POL-6002. | Gone. |
| 2 | Remove POL-6001. | Refused with a reason; no server error. |

<a id="ins-006"></a>
#### INS-006 · Eligibility, authorisation, shares and limits

| Field | |
| --- | --- |
| Module | Insurance |
| User role | AccountsManager |
| Type | Gap |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.accounts (AccountsManager). |
| Test data | As in the steps |
| Requirements | REQ-INS-05 |
| Related cases | E2E-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look for an eligibility check, a pre-authorisation number, the patient's share and a benefit limit. | None exists. Record how each is done by phone or portal of the insurer, and where the number is noted (Q-09). |


### Wards and beds

<a id="wrd-001"></a>
#### WRD-001 · Create a ward with beds

| Field | |
| --- | --- |
| Module | Wards and beds |
| User role | Admin |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | "Test Ward", General, 2 beds, beds T1 Standard and T2 Isolation |
| Requirements | REQ-WRD-01 |
| Related cases | DAT-01 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Create ward and beds. | Both beds Available. |
| 2 | Add T1 again. | Refused as a duplicate. |
| 3 | Add a third bed. | Refused, or the ward's total is corrected. |

<a id="wrd-002"></a>
#### WRD-002 · Clean and release a bed

| Field | |
| --- | --- |
| Module | Wards and beds |
| User role | Nurse |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). G3 is Cleaning. |
| Test data | As in the steps |
| Requirements | REQ-WRD-02 |
| Related cases | INP-004 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Set G3 to Available. | It is offered for admission. |
| 2 | Set G1 (occupied) to Cleaning. | "There is a patient in this bed. Transfer or discharge them first." |
| 3 | Set G2 to Occupied (API). | Refused: a bed is occupied by admitting someone. |

<a id="wrd-003"></a>
#### WRD-003 · Beds out of use

| Field | |
| --- | --- |
| Module | Wards and beds |
| User role | Nurse |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). G4 OutOfService, G5 Reserved. |
| Test data | As in the steps |
| Requirements | REQ-WRD-02 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Try to admit to each. | Neither is offered; the API refuses both. |

<a id="wrd-004"></a>
#### WRD-004 · Deactivate a ward

| Field | |
| --- | --- |
| Module | Wards and beds |
| User role | Admin |
| Type | Negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). W-01 has TP-05. |
| Test data | As in the steps |
| Requirements | REQ-WRD-04 |
| Related cases | INP-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Deactivate W-01. | Refused while a patient is there. |
| 2 | Admit a patient to a bed of W-04 (inactive). | Refused. |

<a id="wrd-005"></a>
#### WRD-005 · Isolation and reservation

| Field | |
| --- | --- |
| Module | Wards and beds |
| User role | Nurse |
| Type | Gap |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). G6 is an isolation bed. |
| Test data | As in the steps |
| Requirements | REQ-WRD-03 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Reserve G6. | Reserved, without a patient's name. |
| 2 | Look for a warning when a patient who needs isolation is admitted to a standard bed. | None exists. Record for REQ-WRD-03. |


### Inpatient care and discharge

<a id="inp-001"></a>
#### INP-001 · Admit from a consultation

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Doctor |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). TP-02 has an open encounter; G2 is Available. |
| Test data | As in the steps |
| Requirements | REQ-INP-01 |
| Related cases | E2E-04 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Choose Admit to a ward, bed G2, reason "Pneumonia". | The stay opens; G2 is Occupied; an Inpatient encounter is open. |
| 2 | Open /beds/wards. | One bed fewer is free. |
| 3 | Admit TP-02 again to G7. | "This patient already has a bed. Transfer them instead." |

<a id="inp-002"></a>
#### INP-002 · Admission needs its data

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Nurse |
| Type | Negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | As in the steps |
| Requirements | REQ-INP-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Submit without a reason. | "Enter the reason for the admission." |
| 2 | Submit without a doctor in charge. | Refused; the field is named. |
| 3 | Submit with bed G1 (occupied, API). | Refused: the bed is Occupied. |
| 4 | Submit with qa.doctor3 (inactive, API). | Refused: choose a doctor from the list. |
| 5 | Open /beds/wards. | No bed changed. |

<a id="inp-003"></a>
#### INP-003 · Ward round and nursing notes

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Doctor, Nurse |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor), qa.nurse (Nurse). TP-05 is admitted. |
| Test data | As in the steps |
| Requirements | REQ-INP-03 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | As doctor save a ward round, as nurse a nursing note. | Both listed with kind, author and time. |
| 2 | Look for edit or delete. | None; a correction is a new note. |
| 3 | As admin write a note (API). | 403. |

<a id="inp-004"></a>
#### INP-004 · Transfer to another ward

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Nurse |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). TP-05 in G1; I1 Available. |
| Test data | As in the steps |
| Requirements | REQ-INP-02 |
| Related cases | E2E-05 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Choose Transfer, bed I1, reason "Needs monitoring". | The patient is in I1; G1 is Cleaning. |
| 2 | Open the bed history of the stay. | Both beds with times that follow without a gap. |
| 3 | Transfer to G5 (Reserved) and to I1 again. | Both refused. |

<a id="inp-005"></a>
#### INP-005 · Medication round

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Nurse |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). TP-05 has M-01 three times a day. |
| Test data | As in the steps |
| Requirements | REQ-INP-04 |
| Related cases | E2E-04 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Set the times 08:00, 14:00, 20:00. | The doses appear in the chart and on /inpatients/medication. |
| 2 | Record the 08:00 dose as Given. | Shown with nurse and time. |
| 3 | Record 14:00 as Refused without, then with a remark. | First refused, then saved. |
| 4 | Mark the 08:00 entry as wrong with a reason. | It stays visible as wrong; the dose can be recorded again. |

<a id="inp-006"></a>
#### INP-006 · The same dose is not recorded twice

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Nurse, Doctor |
| Type | Concurrency |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse), qa.doctor (Doctor). The 20:00 dose is due; two nurses have the page open. |
| Test data | As in the steps |
| Requirements | REQ-INP-04 |
| Related cases | NEG-07 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Both record Given. | One entry; the second sees "Someone else has already recorded this dose." |
| 2 | As nurse stop the medication. | "Only a doctor stops a medication." |
| 3 | As doctor stop it. | No further doses are due. |

<a id="inp-007"></a>
#### INP-007 · Approve the discharge

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Doctor |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). TP-05 has been in W-01 for 3 nights; NIGHT-GEN 100.00. |
| Test data | As in the steps |
| Requirements | REQ-INP-05, REQ-INP-06 |
| Related cases | E2E-10 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Save the summary as a draft. | Saved; the patient is still Admitted. |
| 2 | Approve without a diagnosis. | Refused: kind, diagnosis and course are needed. |
| 3 | Complete and approve. | DischargeApproved; the bill has 3 nights = 300.00; the nurse sees the patient as leaving. |

<a id="inp-008"></a>
#### INP-008 · The patient leaves

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Nurse |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | As in the steps |
| Requirements | REQ-INP-05, REQ-INP-06 |
| Related cases | INP-007 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Choose Patient has left before approval on another stay. | "A doctor has to approve the discharge first." |
| 2 | Do it for the approved stay. | Discharged; bed Cleaning; encounter closed; listed under past stays. |
| 3 | Do it again from an older page. | "This patient has already left the hospital." |

<a id="inp-009"></a>
#### INP-009 · Withdraw the approval

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Doctor |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). Discharge approved, patient still there, fever returns. |
| Test data | As in the steps |
| Requirements | REQ-INP-05, REQ-INP-06 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Choose Withdraw approval. | Admitted again; the summary stays as a draft. |
| 2 | Approve again two days later. | Only the two added nights are added to the bill; the total equals the nights of the whole stay, and none is charged twice. |

<a id="inp-010"></a>
#### INP-010 · Print the discharge summary

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Doctor |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | As in the steps |
| Requirements | REQ-DOC-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open Summary of a discharged stay and print. | Patient, dates, beds, diagnosis, course, medication, follow-up and doctor. |

<a id="inp-011"></a>
#### INP-011 · Discharge with open items

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Doctor |
| Type | Negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). TP-05 has a pending lab order, an Active prescription and an unpaid draft. |
| Test data | As in the steps |
| Requirements | REQ-INP-07 |
| Related cases | NEG-20 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open the discharge page. | The open items are visible. |
| 2 | Approve. | Recommended: a list to confirm. Record the actual result (Q-10). |

<a id="inp-012"></a>
#### INP-012 · Counting nights

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Nurse |
| Type | Boundary |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | In 22:00, out 07:00 next day; in 08:00, out 17:00 the same day; transfer from General to ICU on day 2 of 3 |
| Requirements | REQ-INP-06 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Admit at 22:00 and discharge at 07:00 the next day. | 1 night. |
| 2 | Admit at 08:00 and discharge at 17:00 the same day. | 1 night, the minimum. |
| 3 | Admit to General on day 1, transfer to ICU on day 2, discharge on day 4. | 1 General and 2 ICU nights: 900.00. |
| 4 | Add the nights of each invoice. | Never more than the length of the stay. |

<a id="inp-013"></a>
#### INP-013 · Requests, acceptance and care plans

| Field | |
| --- | --- |
| Module | Inpatients |
| User role | Doctor |
| Type | Gap |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | As in the steps |
| Requirements | REQ-INP-08 |
| Related cases | INP-004 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look for an admission request with approval, acceptance by the receiving ward, a diet order and a care plan. | None exists; notes are used. Record for REQ-INP-08. |
