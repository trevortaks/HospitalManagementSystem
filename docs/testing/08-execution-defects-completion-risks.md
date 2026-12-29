# Execution, defects, completion and risks (sections 15 to 18)

[Contents](README.md)

## 15. Test execution strategy

### Order of work

| Stage | Content | Who | Done when |
| --- | --- | --- | --- |
| 1. Preparation | Environment, data, answers to the open questions | QA lead, product owner | Entry criteria hold |
| 2. Smoke | List below, on every build | QA | All pass, else the build goes back |
| 3. Functional | Role and module cases, Critical first | QA | Critical and High run |
| 4. Integration and data | INT, DAT and the queries | QA, developer | No Critical or High open |
| 5. End to end | E2E-01 to E2E-15 with one person for each role | QA with hospital staff | All pass |
| 6. Security and non-functional | SEC, NFR | QA, external tester, operations | Targets met or accepted |
| 7. Regression | List below, after the last fix | QA | All pass |
| 8. User acceptance | E2E workflows with the hospital's own staff and invented patients | Heads of departments | Signed |
| 9. After deployment | Smoke cases that only read | QA | Pass |

### Priorities

| Priority | Meaning | When |
| --- | --- | --- |
| Critical | Patient safety, confidentiality, money, or a department cannot work | Every cycle |
| High | An important function fails, with a way around it | Every release |
| Medium | Less used function | Every main release, and when the module changes |
| Low | Comfort, rare | When time allows |

### Smoke tests (about 45 minutes)

SEC-01, PAT-001, APT-001, REC-001, TRI-001, ENC-001, LAB-002, PHA-002, ENC-003, BIL-003, INP-001, POR-004, REP-001.

### Sanity tests

After a fix: the failed case, its related cases, the access case of the module for two roles, and the smoke test of the module.

### Regression

- **Always:** all Critical cases, E2E-01 to E2E-08, E2E-10 and E2E-11, NEG-01 to NEG-08, and queries DB-01 to DB-10.
- **By change:** a changed module brings all of its cases and those that name it as related.
- **Automated today:** the repository's own unit, API, database and browser tests run on each push. New automated tests follow the order: money, medication, parallel work, access matrix, end to end.

### Integration and user acceptance

Integration tests run from the inside out: reception to triage to consultation, orders and results, pharmacy and stock, billing and finance, wards, then leave, portal and messages. For acceptance each department names two users. They work with the workflows, not with single screens, and decide about gap cases together with the product owner.

### Entry and exit

| | Entry | Exit |
| --- | --- | --- |
| Cycle | Build passed the automated tests and smoke; data loaded; questions for the module answered | All planned cases run; results recorded; defects reported |
| Release | All cycles closed | Criteria of section 17 |
| Stop | Smoke fails, data is damaged, or a defect blocks more than 20 % of the planned cases | Fixed and smoke repeated |

### How to record a run

Use the workbook: set **Status** to Pass, Fail or Blocked, write what happened under **Actual result**, and put the defect number there. Keep one copy for each cycle. A gap case passes when the absence is confirmed and the manual rule is written down.

## 16. Defect management process

1. **Report** with case ID, build, role, steps, data, expected and actual result, time, and a picture with invented data only.
2. **Triage** daily by QA lead, developer and product owner: severity, priority, owner.
3. **Fix** in a branch, with an automated test that failed before.
4. **Verify** by the person who reported it, with the related cases.
5. **Close**, or reopen with new facts. *Deferred* needs the product owner, and for clinical matters the clinical lead, in writing.

States: New → Confirmed → In progress → Fixed → Verified → Closed; also Rejected, Duplicate, Deferred, Reopened.

| Severity | Meaning | Example |
| --- | --- | --- |
| Critical | Harm to patients, wrong patient, data loss, confidentiality broken, wrong money, no work possible | A result on another patient's record |
| High | Main function fails or a safeguard is missing | Dispensing the same prescription twice |
| Medium | Function limited, with a way around | A list does not filter by date |
| Low | Appearance, wording | A label is cut off |

| Priority | Start | Goal |
| --- | --- | --- |
| P1 | At once | 1 working day |
| P2 | Within 1 working day | Before the release |
| P3 | Next planning | One of the next releases |
| P4 | When time allows | – |

These times are proposals. **Security or confidentiality defects are never written in the public repository**; use the private channel of the owner.

## 17. Test coverage and completion criteria

### Completion criteria for production

1. All Critical cases run and passed; at least 95 % of the High and 90 % of the Medium cases passed.
2. No Critical defect open. High defects only with a written decision of the product owner and, where patients are concerned, the clinical lead.
3. Every gap case has a decision: accept with a manual rule, or build first.
4. DB-01 to DB-08 and DB-10 find nothing, and DB-09 equals the reports.
5. A restore on a new server succeeded within the approved time (NFR-11).
6. The heads of departments signed the acceptance.

### Go-live list: these must pass

| Area | Cases |
| --- | --- |
| Whole workflows | E2E-01 to E2E-08, E2E-10, E2E-11, E2E-13 |
| Right patient | PAT-003, PAT-012, INT-03, INT-04, DAT-04 |
| Medication | PHA-002, PHA-003, PHA-004, PHA-005, PHA-011, INP-005, INP-006 |
| Results | LAB-002, LAB-005, LAB-007, IMG-002, IMG-003 |
| Beds and discharge | INP-004, INP-007, INP-008, NEG-03, WRD-004 |
| Money | BIL-003, BIL-004, BIL-007, FIN-001, FIN-002, FIN-009, DAT-09, NEG-06 |
| Access | SEC-01, SEC-06, SEC-08, SEC-09, SEC-10, SEC-13, POR-004 |
| Recovery | NFR-10, NFR-11, NEG-23, DAT-07 |

### Measures

| Measure | How | Goal |
| --- | --- | --- |
| Progress | Cases run ÷ planned | 100 % of Critical and High |
| Pass rate | Passed ÷ run, for each priority | As above |
| Requirement coverage | Requirements with a passed case ÷ all confirmed and assumed | 100 % |
| Defect density | Defects for each module and 10 cases | Falls with each cycle |
| Leakage | Defects found after release ÷ all | Below 5 % |
| Reopened | Reopened ÷ fixed | Below 5 % |

### Coverage by module

*Own* cases carry the prefix of the module; *others* also test one of its requirements.

| Module | Own cases | Critical | High | Medium | Low | Others | Requirements |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Patients | 16 | 5 | 8 | 3 | 0 | 9 | 11 |
| Appointments | 13 | 5 | 6 | 2 | 0 | 13 | 9 |
| Doctor schedules | 5 | 1 | 3 | 1 | 0 | 6 | 3 |
| Reception | 6 | 3 | 3 | 0 | 0 | 6 | 3 |
| Triage | 5 | 1 | 3 | 1 | 0 | 3 | 3 |
| Encounters | 8 | 4 | 3 | 1 | 0 | 8 | 6 |
| Laboratory | 11 | 6 | 4 | 1 | 0 | 6 | 7 |
| Radiology | 6 | 3 | 3 | 0 | 0 | 4 | 4 |
| Pharmacy | 14 | 7 | 7 | 0 | 0 | 8 | 8 |
| Billing | 12 | 6 | 6 | 0 | 0 | 20 | 8 |
| Finance | 11 | 6 | 4 | 1 | 0 | 10 | 5 |
| Insurance | 6 | 3 | 3 | 0 | 0 | 3 | 5 |
| Wards and beds | 5 | 1 | 4 | 0 | 0 | 0 | 4 |
| Inpatients | 13 | 7 | 5 | 1 | 0 | 14 | 8 |
| Theatre | 2 | 0 | 1 | 1 | 0 | 1 | 1 |
| Inventory | 9 | 2 | 5 | 2 | 0 | 7 | 4 |
| Purchasing | 5 | 2 | 2 | 1 | 0 | 6 | 3 |
| Human resources | 7 | 2 | 3 | 2 | 0 | 5 | 4 |
| Administration | 5 | 2 | 2 | 1 | 0 | 5 | 2 |
| Configuration | 5 | 0 | 3 | 2 | 0 | 9 | 2 |
| Notifications | 5 | 0 | 3 | 1 | 1 | 5 | 2 |
| Patient portal | 6 | 4 | 0 | 2 | 0 | 5 | 4 |
| Reports | 7 | 1 | 4 | 2 | 0 | 3 | 3 |
| Quality | 3 | 0 | 2 | 1 | 0 | 0 | 1 |
| Facilities | 2 | 0 | 0 | 1 | 1 | 1 | 1 |
| Audit | 2 | 1 | 1 | 0 | 0 | 2 | 2 |
| Results | 0 | 0 | 0 | 0 | 0 | 9 | 2 |
| Security | 23 | 12 | 10 | 1 | 0 | 214 | 8 |
| Non-functional | 21 | 3 | 15 | 3 | 0 | 9 | 6 |
| Documents | 0 | 0 | 0 | 0 | 0 | 6 | 1 |

### Coverage by role

| Role | Role scenarios | Access | Module | End to end | Other | Total |
| --- | --- | --- | --- | --- | --- | --- |
| Admin | 4 | 4 | 45 | 4 | 29 | 86 |
| Doctor | 3 | 20 | 38 | 14 | 36 | 111 |
| Nurse | 3 | 22 | 26 | 9 | 25 | 85 |
| Receptionist | 2 | 23 | 30 | 8 | 30 | 93 |
| Pharmacist | 1 | 22 | 24 | 4 | 23 | 74 |
| LabTechnician | 1 | 23 | 7 | 4 | 16 | 51 |
| Radiologist | 1 | 23 | 3 | 1 | 16 | 44 |
| AccountsManager | 2 | 23 | 29 | 11 | 26 | 91 |
| HRManager | 2 | 22 | 7 | 1 | 18 | 50 |
| Patient | 2 | 22 | 6 | 2 | 18 | 50 |

### Coverage of the workflows

● the role or module takes part.

| Case | Workflow | Admin | Doctor | Nurse | Reception | Pharmacist | Lab | Radiology | Accounts | HR | Patient |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| E2E-01 | Normal outpatient visit, from registration to a paid invoice |  | ● | ● | ● | ● | ● |  | ● |  |  |
| E2E-02 | Walk-in patient |  | ● | ● | ● |  |  |  | ● |  |  |
| E2E-03 | Emergency patient with unknown identity is treated and admitted |  | ● | ● | ● |  |  | ● | ● |  |  |
| E2E-04 | Inpatient admission and three days of care |  | ● | ● |  | ● | ● |  | ● |  |  |
| E2E-05 | Transfer from general ward to ICU and back |  | ● | ● |  |  |  |  | ● |  |  |
| E2E-06 | Laboratory workflow with a cancelled and a critical test |  | ● | ● |  |  | ● |  | ● |  |  |
| E2E-07 | Pharmacy workflow, from an empty shelf to a dispensed prescription | ● | ● |  |  | ● |  |  | ● |  |  |
| E2E-08 | Medical-aid patient |  | ● |  | ● |  |  |  | ● |  |  |
| E2E-09 | Surgical patient, as far as the system supports it |  | ● | ● |  |  |  |  | ● |  |  |
| E2E-10 | Discharge with medication and final bill |  | ● | ● | ● | ● |  |  | ● |  |  |
| E2E-11 | Service paid for but not given | ● | ● |  |  |  | ● |  | ● |  |  |
| E2E-12 | Readmission within 30 days | ● | ● | ● | ● |  |  |  |  |  |  |
| E2E-13 | From portal sign-up to a finished visit |  | ● |  | ● |  |  |  |  |  | ● |
| E2E-14 | Doctor on leave with booked patients |  | ● |  | ● |  |  |  |  | ● | ● |
| E2E-15 | Set up a new hospital and treat the first patient | ● | ● | ● | ● | ● | ● |  | ● |  |  |

| Case | Reception | Triage | Consultation | Lab | Imaging | Pharmacy | Stock | Ward | Billing | Insurance | Portal, messages |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| E2E-01 | ● | ● | ● | ● |  | ● | ● |  | ● |  |  |
| E2E-02 | ● | ● | ● |  |  |  |  |  | ● |  |  |
| E2E-03 | ● | ● | ● | ● | ● |  |  | ● |  |  |  |
| E2E-04 |  |  | ● | ● |  | ● | ● | ● | ● |  |  |
| E2E-05 |  |  |  |  |  |  |  | ● | ● |  |  |
| E2E-06 |  |  | ● | ● |  |  |  |  | ● |  |  |
| E2E-07 |  |  |  |  |  | ● | ● |  | ● |  |  |
| E2E-08 | ● |  | ● | ● | ● |  |  |  | ● | ● |  |
| E2E-09 |  |  | ● | ● |  | ● |  | ● | ● |  |  |
| E2E-10 | ● |  |  |  |  | ● | ● | ● | ● |  |  |
| E2E-11 |  |  |  | ● |  |  |  |  | ● |  |  |
| E2E-12 | ● |  | ● |  |  |  |  | ● |  |  |  |
| E2E-13 | ● |  | ● |  |  | ● |  |  |  |  | ● |
| E2E-14 | ● |  |  |  |  |  |  |  |  |  | ● |
| E2E-15 | ● | ● | ● | ● |  | ● | ● | ● | ● |  |  |

### Coverage review

The catalogue was compared with the request, the role matrix, the pages and the requirements. Results:

- Every requirement has at least one case, every role has positive, negative and access cases, and each of the twelve requested workflows is present; three were added (portal, doctor on leave, new hospital).
- The states of section 3 are tested with permitted and forbidden changes: appointments completely (APT-009, NEG-12), the other records in their module cases.
- Areas added in the review: calendar feed, message queue, facilities, quality, predictions, migration of existing data, print addresses and work counts in the menu.
- Not covered on purpose: content and medical correctness of master data, connections that do not exist, and the hospital's paper procedures.

## 18. Risks, dependencies and outstanding questions

### Risks

| Risk | Effect | What to do |
| --- | --- | --- |
| Tests on the live system | Real records changed | Separate system; no test accounts in production |
| No signed requirements | Dispute about defects | Approve section 14 before stage 3 |
| Missing clinical safeguards (allergy, critical results, amendments) | Harm to patients | Decide Q-05 and Q-06 before go-live; manual rules and training until then |
| Duplicate patient records | Split history | Decide Q-03; train reception to search first |
| Broad roles | People see or do more than they need | Decide Q-02 and Q-04 |
| Every push to `main` goes live | An untested change reaches patients | Release only from tested commits |
| Sessions are lost on deployment | Typed text lost | Deploy outside busy hours |
| Backups not yet set up on the server | Data loss | NFR-10 and NFR-11 before go-live |

### Dependencies

Test server and domain, test mail and text accounts, two trained users for each department, database access for QA, written permission for the penetration test, answers to the questions below.

### Outstanding questions

| ID | Question | For | Blocks |
| --- | --- | --- | --- |
| Q-01 | Is theatre management needed, and with which rules? | Hospital management | THR-001, E2E-09 |
| Q-02 | Are the ten roles enough? What happens when someone changes duty, as a role cannot be changed? | Management | Section 4, ADM-005 |
| Q-03 | How are duplicate patients prevented and resolved? | Records | PAT-004, PAT-011 |
| Q-04 | May every doctor and nurse open every patient, and reception see vitals of a visit? | Clinical lead, data protection | SEC-11, ROL-REC-02 |
| Q-05 | How are critical results reported and wrong results or reports corrected? | Laboratory, radiology | LAB-006, LAB-007, IMG-006 |
| Q-06 | Are allergy warnings, partial dispensing, substitution, returns and a controlled-drug register needed? | Pharmacy | PHA-009 to PHA-012 |
| Q-07 | Who is responsible when another doctor takes over a visit? | Clinical lead | ENC-008 |
| Q-08 | Who may give discounts and waivers, and are deposits taken? | Finance | BIL-012 |
| Q-09 | Which rules apply to claims: order of states, resubmission, amounts, link to the invoice, eligibility, authorisation? | Finance | INS-003, INS-006, INT-11 |
| Q-10 | May a patient be discharged with open results, prescriptions or bills? | Clinical lead, finance | INP-011 |
| Q-11 | May a partly received order be cancelled, and may one person ask and approve? | Purchasing | PRO-003, PRO-004 |
| Q-12 | Should patients see results and invoices in the portal? | Clinical lead | POR-006 |
| Q-13 | Is it acceptable that unsaved text is lost when the session ends? | Clinical lead | NEG-18 |
| Q-14 | Must opening a patient record be logged? | Data protection | SEC-12 |
| Q-15 | How long are records kept, and who deletes them? | Legal | NFR-17 |
| Q-16 | Who may delete a patient record? | Records | ROL-NUR-03 |
| Q-17 | Are the targets in section 12 and the recovery times approved? | Management | NFR-01 to NFR-11 |
| Q-18 | How is a patient's death recorded, and must it stop bookings and admissions? | Clinical lead, records | PAT-014, NEG-22 |
