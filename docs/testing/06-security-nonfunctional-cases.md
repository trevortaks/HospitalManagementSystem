# Security and non-functional cases (sections 11 and 12)

[Contents](README.md)

## 11. Security and access control test cases

The access cases for each role are in section 5.

<a id="sec-01"></a>
#### SEC-01 · Sign in and wrong sign-in

| Field | |
| --- | --- |
| Module | Security |
| User role | All roles |
| Type | Authentication |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Accounts of the roles in section 13. |
| Test data | As in the steps |
| Requirements | REQ-SEC-01, REQ-SEC-03 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Sign in with the right password. | The role's start page. |
| 2 | Use a wrong password, an unknown user and the user of an inactive account. | The same message for all: "Invalid username or password." |
| 3 | Look at the address, page source and log. | No password anywhere. |

<a id="sec-02"></a>
#### SEC-02 · Guessing passwords is slowed down

| Field | |
| --- | --- |
| Module | Security |
| User role | Anonymous |
| Type | Authentication |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Nobody is signed in. |
| Test data | As in the steps |
| Requirements | REQ-SEC-03 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Try 12 wrong passwords for one username within a minute. | From the 11th on: too many attempts (429), also with the right password. |
| 2 | Wait a minute and use the right one. | Works. |

<a id="sec-03"></a>
#### SEC-03 · Password reset

| Field | |
| --- | --- |
| Module | Security |
| User role | All roles |
| Type | Authentication |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Accounts of the roles in section 13. |
| Test data | As in the steps |
| Requirements | REQ-SEC-03 |
| Related cases | ADM-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Ask for a link for a known and an unknown address. | The same answer for both. |
| 2 | Use the link, then use it again. | New password works; the second use is refused; other sessions of the user end. |
| 3 | Ask four times in an hour. | At most three emails. |

<a id="sec-04"></a>
#### SEC-04 · Second factor

| Field | |
| --- | --- |
| Module | Security |
| User role | Doctor |
| Type | Authentication |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | As in the steps |
| Requirements | REQ-SEC-05 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Set up the authenticator app. | Ten recovery codes, shown once. |
| 2 | Sign in with a wrong code 5 times, an already used code and a valid one. | Refused, refused, accepted. |
| 3 | Sign in with a recovery code twice. | Works once. |

<a id="sec-05"></a>
#### SEC-05 · Idle time and sign-out

| Field | |
| --- | --- |
| Module | Security |
| User role | All roles |
| Type | Session |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Accounts of the roles in section 13. |
| Test data | As in the steps |
| Requirements | REQ-SEC-04 |
| Related cases | NEG-18 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Leave a session idle for more than 60 minutes, then click. | Sign-in page. |
| 2 | Sign out and press back. | No patient data is shown. |
| 3 | Look at the session cookie. | HttpOnly, SameSite, Secure in production; no token in the page. |

<a id="sec-06"></a>
#### SEC-06 · Rights end at once

| Field | |
| --- | --- |
| Module | Security |
| User role | Admin |
| Type | Session |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). A user is signed in on web and has an API token. |
| Test data | As in the steps |
| Requirements | REQ-SEC-04, REQ-ADM-02 |
| Related cases | ADM-002, HR-006 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Deactivate a user who is signed in; click in that user's browser. | Sign-in page. |
| 2 | Call the API with the earlier token. | 401. |
| 3 | Activate again, sign in, then use Sign out everywhere. | Page and token end again. |
| 4 | Sign in on two devices and change the password on one. | The other device has to sign in again. |

<a id="sec-07"></a>
#### SEC-07 · The same account on several devices

| Field | |
| --- | --- |
| Module | Security |
| User role | Doctor |
| Type | Session |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | As in the steps |
| Requirements | REQ-SEC-08 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Sign in on two browsers. | Both work; there is no limit. Record for REQ-SEC-08. |

<a id="sec-08"></a>
#### SEC-08 · Role by menu, address and API

| Field | |
| --- | --- |
| Module | Security |
| User role | All roles |
| Type | Authorisation |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Accounts of the roles in section 13. |
| Test data | As in the steps |
| Requirements | REQ-SEC-02 |
| Related cases | ACC-A-00 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | For each role run the access cases ACC-… of section 5. | Menu, page and API agree with the matrix. |
| 2 | Compare the count of API operations with the matrix (334 checked). | New operations are added to the matrix before release. |

<a id="sec-09"></a>
#### SEC-09 · Patient data of others is out of reach

| Field | |
| --- | --- |
| Module | Security |
| User role | Patient |
| Type | Authorisation |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient). qa.patient and ids of TP-12's appointment, prescription, invoice and encounter. |
| Test data | As in the steps |
| Requirements | REQ-POR-02 |
| Related cases | POR-004 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open staff pages and API addresses with these ids. | 403 or 404; the answer does not say whether the record exists. |
| 2 | Send own requests with TP-12's patientId in the body. | It is ignored or refused. |

<a id="sec-10"></a>
#### SEC-10 · Clinical content only where the role needs it

| Field | |
| --- | --- |
| Module | Security |
| User role | Nurse, Receptionist, Pharmacist |
| Type | Confidentiality |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse), qa.reception (Receptionist), qa.pharm (Pharmacist). |
| Test data | As in the steps |
| Requirements | REQ-PAT-07 |
| Related cases | PAT-010 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | As receptionist open the encounter, lab, imaging and prescription addresses of TP-02. | 403. |
| 2 | Read the API answers of allowed pages in the browser tools. | They hold no fields that the page hides from this role. |

<a id="sec-11"></a>
#### SEC-11 · Access by department or treating team

| Field | |
| --- | --- |
| Module | Security |
| User role | Doctor, Nurse |
| Type | Gap |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor), qa.nurse (Nurse). |
| Test data | As in the steps |
| Requirements | REQ-SEC-07 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | As qa.doctor2 open a patient of qa.doctor. | Possible: rights are by role only. The hospital decides whether that is acceptable (Q-04). |

<a id="sec-12"></a>
#### SEC-12 · Security events in the audit log

| Field | |
| --- | --- |
| Module | Security |
| User role | Admin |
| Type | Auditability |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-AUD-01, REQ-AUD-02 |
| Related cases | AUD-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Sign in, and fail to sign in once. | Record which of the two is in the log. |
| 2 | Change a password, deactivate a user, end the sessions. | Each entry has user, time and target. |
| 3 | Change a price and a finance rule. | Old and new value. |
| 4 | Open a patient record as doctor. | Record whether it is logged (Q-14). |

<a id="sec-13"></a>
#### SEC-13 · Nothing opens without signing in

| Field | |
| --- | --- |
| Module | Security |
| User role | Anonymous |
| Type | Authorisation |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Nobody is signed in. |
| Test data | As in the steps |
| Requirements | REQ-SEC-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open every page of section 3 and every API operation without a session. | Pages lead to sign-in; the API answers 401. Exceptions: home, sign-in pages, sign-up, calendar feed. |
| 2 | Open /auth/register after the first Admin exists. | Sign-in page; the API answers 403. |

<a id="sec-14"></a>
#### SEC-14 · Forged form posts

| Field | |
| --- | --- |
| Module | Security |
| User role | Receptionist |
| Type | Security |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | As in the steps |
| Requirements | REQ-SEC-06 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send a form post to /patients/create without the page's token. | Nothing saved; "This page had expired, so nothing was saved." |
| 2 | Send one from a page of another site while signed in. | Nothing saved. |

<a id="sec-15"></a>
#### SEC-15 · Changed tokens

| Field | |
| --- | --- |
| Module | Security |
| User role | Any |
| Type | Security |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-SEC-06 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Change the role inside a token, use one with another signature, one that has expired. | 401 each. |

<a id="sec-16"></a>
#### SEC-16 · Scripts and SQL in text fields

| Field | |
| --- | --- |
| Module | Security |
| User role | Receptionist, Patient |
| Type | Security |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist), qa.patient (Patient). |
| Test data | `<script>alert(1)</script>`, `"><img src=x onerror=alert(1)>`, `' OR 1=1--` |
| Requirements | REQ-SEC-06 |
| Related cases | NEG-10 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Save the texts as patient name, encounter note and portal request. | Saved as text or refused; no script runs. |
| 2 | Open each page, print and message that shows them. | The text is shown as typed. |
| 3 | Enter `' OR 1=1--` in every search. | Nothing extra is found; no error. |

<a id="sec-17"></a>
#### SEC-17 · Headers and transport

| Field | |
| --- | --- |
| Module | Security |
| User role | Any |
| Type | Security |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-SEC-06 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open the site with http. | Moved to https. |
| 2 | Read the headers. | Content-Security-Policy, X-Frame-Options DENY, nosniff, Referrer-Policy, and no caching of pages with data. |
| 3 | Scan the server from outside. | Only the web ports answer; database and API do not. |

<a id="sec-18"></a>
#### SEC-18 · Extra fields in requests

| Field | |
| --- | --- |
| Module | Security |
| User role | All roles |
| Type | Security |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Accounts of the roles in section 13. |
| Test data | role "Admin" at sign-up; isActive, createdByUserId, status and amounts in update requests |
| Requirements | REQ-SEC-06 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Sign up with an extra field role "Admin". | A patient account. |
| 2 | Send an update of the own portal profile with another patientId and medicalRecordNumber. | The fields are ignored. |
| 3 | Record a payment with another recordedByUserId. | The signed-in user is recorded. |
| 4 | Report an incident for another user. | The signed-in user is recorded. |

<a id="sec-19"></a>
#### SEC-19 · Calendar links cannot be guessed and tell little

| Field | |
| --- | --- |
| Module | Security |
| User role | Anonymous, Doctor |
| Type | Security |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | As in the steps |
| Requirements | REQ-SCH-03 |
| Related cases | SCH-005 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Change one character of a link. | Not found. |
| 2 | Read the file. | No clinical text. |

<a id="sec-20"></a>
#### SEC-20 · Uploaded logo

| Field | |
| --- | --- |
| Module | Security |
| User role | Admin |
| Type | Security |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | SVG with a script, an HTML file named .png, 2001 × 2001 pixels |
| Requirements | REQ-CFG-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Upload each. | Refused. |

<a id="sec-21"></a>
#### SEC-21 · Prints and exports respect the role

| Field | |
| --- | --- |
| Module | Security |
| User role | Any |
| Type | Security |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-REP-03, REQ-DOC-01 |
| Related cases | REP-007 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open the print addresses (receipt, summary, reports) as roles without access. | 403. |

<a id="sec-22"></a>
#### SEC-22 · Secrets

| Field | |
| --- | --- |
| Module | Security |
| User role | QA with server access |
| Type | Security |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-NFR-03, REQ-SEC-03 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Search the repository, images, logs and pages for passwords, keys and the token secret. | None. |
| 2 | Read a password field in the database. | Only a slow hash. |

<a id="sec-23"></a>
#### SEC-23 · Independent penetration test

| Field | |
| --- | --- |
| Module | Security |
| User role | External tester |
| Type | Security |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Written permission of the hospital; a test system with invented data. |
| Test data | As in the steps |
| Requirements | REQ-SEC-02 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Have the OWASP Top 10 and API Security Top 10 tested. | No open Critical or High finding before go-live. |

## 12. Non-functional test plan

### Targets

Proposals, to be approved by the hospital (Q-17). PERFORMANCE.md shows medians below 100 ms for most pages and up to about 0.5 s for two finance reports, for one user at a time. Behaviour with many users has not been measured yet.

| Area | Cases | Target |
| --- | --- | --- |
| Performance | NFR-01 | Median below 500 ms, 95 % below 1 s |
| Load | NFR-02, NFR-03 | 150 users, 400 visits an hour; 95 % below 2 s; errors below 0.1 % |
| Stress | NFR-04 | Refuses clearly; normal again within 5 minutes |
| Concurrent users | NFR-05 | No duplicate or lost records |
| Scalability | NFR-08 | Five times the data, lists less than 1.5 times slower |
| Availability | NFR-09 | 99.5 % in a month; planned work outside busy hours |
| Reliability | NFR-06, NFR-07 | 72 hours level; restart without data loss |
| Backup and restore | NFR-10 | Daily, encrypted, verified |
| Disaster recovery | NFR-11 | At most 24 hours of data lost; 8 hours on a new server |
| Usability | NFR-12 | 4 of 5 new users finish without help |
| Accessibility | NFR-13 | WCAG 2.1 AA |
| Browsers and mobile | NFR-14 | Current Chrome, Edge, Firefox, Safari; from 375 px |
| Security | NFR-20, SEC-23 | No Critical or High open |
| Auditability | NFR-16 | Each change traced to a person |
| Data retention | NFR-17 | Rule approved |
| Error handling | NFR-18 | No technical details shown |
| Network recovery | NFR-19 | No duplicates after a break |
| Monitoring | NFR-21 | Failure noticed within 5 minutes |

<a id="nfr-01"></a>
#### NFR-01 · Page times at hospital volume

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | All staff roles |
| Type | Performance |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Accounts of the roles in section 13. Database of at least 20,000 patients and 60,000 visits (the PageMeasurements tool makes it). |
| Test data | As in the steps |
| Requirements | REQ-NFR-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open each page of PERFORMANCE.md 11 times. | Median below 500 ms on the server, 95 % below 1 s; compare with the table there. |

<a id="nfr-02"></a>
#### NFR-02 · Busiest outpatient morning

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | All staff roles |
| Type | Load |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Accounts of the roles in section 13. |
| Test data | 150 signed-in users for 60 minutes: 40 reception, 40 nurses, 40 doctors, 10 laboratory and imaging, 10 pharmacy, 10 accounts; 400 visits run through E2E-01 |
| Requirements | REQ-NFR-01 |
| Related cases | NFR-04 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Start with 10 users and add 10 each minute up to 150. | No errors while rising. |
| 2 | Hold 150 users for 60 minutes. | 95 % of pages below 2 s; errors below 0.1 %. |
| 3 | Watch processor, memory and database connections. | Below 80 %; no steady growth. |
| 4 | Run DB-01 to DB-10 afterwards. | Clean; the number of visits, payments and dispensings equals the script's count. |

<a id="nfr-03"></a>
#### NFR-03 · Many admissions

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | Nurse, Doctor |
| Type | Load |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse), qa.doctor (Doctor). |
| Test data | 60 admissions, 40 transfers and 60 discharges in one hour, 300 inpatients, medication round for 100 patients at 08:00 |
| Requirements | REQ-NFR-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Run the load. | No double bed; the round page opens below 2 s. |

<a id="nfr-04"></a>
#### NFR-04 · Find the limit

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | All staff roles |
| Type | Stress |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Accounts of the roles in section 13. |
| Test data | As in the steps |
| Requirements | REQ-NFR-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Raise the users from 150 in steps of 50 until 5 % fail. | The limit is written down; the system refuses clearly and recovers within 5 minutes after the load ends. |

<a id="nfr-05"></a>
#### NFR-05 · Many users with conflicts

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | All staff roles |
| Type | Concurrency |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Accounts of the roles in section 13. |
| Test data | As in the steps |
| Requirements | REQ-NFR-01 |
| Related cases | NEG-01 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Let 50 users book, dispense and pay on 10 records. | No duplicates; waiting stays below 5 s. |

<a id="nfr-06"></a>
#### NFR-06 · Three days of normal load

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | All staff roles |
| Type | Endurance |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Accounts of the roles in section 13. |
| Test data | As in the steps |
| Requirements | REQ-NFR-02 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Run 50 users for 72 hours. | Memory and connections stay level; no rise in answer times. |

<a id="nfr-07"></a>
#### NFR-07 · Restarts

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | QA with server access |
| Type | Reliability |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-NFR-02 |
| Related cases | NEG-24 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Restart the web app during use. | Back within a minute; users sign in again if sessions are kept in memory. |
| 2 | Restart the API. | Pages show a readable error meanwhile and then work. |
| 3 | Restart PostgreSQL. | The API connects again without a restart. |
| 4 | Compare the last saved records. | All are there. |

<a id="nfr-08"></a>
#### NFR-08 · Growth

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | QA with server access |
| Type | Scalability |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-NFR-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Repeat NFR-01 with 100,000 patients and 300,000 visits. | Times for lists grow by less than half; Balances and Revenue are watched, as they read all open invoices. |

<a id="nfr-09"></a>
#### NFR-09 · Release and rollback

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | QA with server access |
| Type | Availability |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-NFR-02 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Deploy to a test server a release that does not start. | The former release runs again; the deploy is reported as failed. |
| 2 | Measure the interruption of a normal deploy. | Within the agreed time; done outside busy hours. |

<a id="nfr-10"></a>
#### NFR-10 · Make and check a backup

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | QA with server access |
| Type | Backup |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Backup set up on a test server as in BACKUP_AND_RECOVERY.md. |
| Test data | As in the steps |
| Requirements | REQ-NFR-03 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Run the backup and the verification. | An encrypted set; verification succeeds; System Status shows it. |
| 2 | Change one byte in a copy of the set and verify. | Reported as damaged. |

<a id="nfr-11"></a>
#### NFR-11 · Restore on a new server

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | QA with server access |
| Type | Disaster recovery |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-NFR-03 |
| Related cases | NFR-10 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Restore the last set on an empty server with the guide only, and measure the time. | Records and files as of the backup; within the approved time (proposal 8 hours; at most 24 hours of data lost). |
| 2 | Run the smoke tests and DB-01 to DB-10. | Pass. |

<a id="nfr-12"></a>
#### NFR-12 · New users do their main task without help

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | Receptionist, Nurse, Doctor |
| Type | Usability |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist), qa.nurse (Nurse), qa.doctor (Doctor). |
| Test data | 5 people for each role; tasks: register and check in, triage, consultation with order |
| Requirements | REQ-NFR-04 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Observe them. | At least 4 of 5 finish without help; no wrong patient is chosen. |

<a id="nfr-13"></a>
#### NFR-13 · Keyboard, screen reader, contrast

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | All roles |
| Type | Accessibility |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Accounts of the roles in section 13. |
| Test data | As in the steps |
| Requirements | REQ-NFR-04 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Run E2E-01 with the keyboard only. | Every action can be reached; focus is visible; dialogs return the focus. |
| 2 | Run an automatic WCAG 2.1 AA check on every page, and a screen reader on five forms. | No serious findings; errors are read out. |

<a id="nfr-14"></a>
#### NFR-14 · Browsers and devices

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | All roles |
| Type | Compatibility |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Accounts of the roles in section 13. |
| Test data | Current Chrome, Edge, Firefox, Safari; 1366 × 768, a tablet of 768 px, a phone of 375 px |
| Requirements | REQ-NFR-04 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Run the smoke tests in Chrome, Edge, Firefox and Safari on a computer. | All pass and look alike. |
| 2 | Run them on a tablet of 768 px. | Boards and the medication round work by touch. |
| 3 | Run them on a phone of 375 px. | No sideways scrolling of the page; wide tables scroll inside. |
| 4 | Print a receipt and a discharge summary from each browser. | Complete, without menu. |

<a id="nfr-15"></a>
#### NFR-15 · New installation and update

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | QA with server access |
| Type | Installation |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-NFR-02 |
| Related cases | DAT-16, E2E-15 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Install on an empty server with DEPLOYMENT.md only. | The first Admin can sign in. |
| 2 | Install the previous release on another server, fill it with test data, and update it. | Data complete; migrations ran once. |
| 3 | Write down each step the guide does not explain. | Passed to the owner. |

<a id="nfr-16"></a>
#### NFR-16 · Trace one patient's case

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | Admin |
| Type | Auditability |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-AUD-01 |
| Related cases | SEC-12 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | From the audit log alone tell who registered, changed, discharged and billed TP-05. | Every change is there with user and time. |

<a id="nfr-17"></a>
#### NFR-17 · Keeping and deleting records

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | Admin |
| Type | Retention |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | As in the steps |
| Requirements | REQ-NFR-05 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Compare the legal periods for medical and financial records with the system. | No rule exists in the system; the hospital decides (Q-15). |

<a id="nfr-18"></a>
#### NFR-18 · Error pages in production mode

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | All roles |
| Type | Error handling |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Accounts of the roles in section 13. |
| Test data | As in the steps |
| Requirements | REQ-NFR-06 |
| Related cases | NEG-09 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Cause 403, 404, 409 and 500. | Readable text, a way back, no stack trace, table names or versions. |

<a id="nfr-19"></a>
#### NFR-19 · Bad connection

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | All roles |
| Type | Network recovery |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Accounts of the roles in section 13. |
| Test data | 10 % lost packets, 500 ms delay; 30 seconds without network |
| Requirements | REQ-NFR-06 |
| Related cases | NEG-17, MSG-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Run E2E-02. | Slower, but complete and without duplicates; after 30 seconds the user can go on. |

<a id="nfr-20"></a>
#### NFR-20 · Automatic security checks

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | QA with server access |
| Type | Security |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-SEC-06 |
| Related cases | SEC-23 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Check the packages and images for known weaknesses and run a passive web scan. | No Critical or High without a decision. |

<a id="nfr-21"></a>
#### NFR-21 · Problems are noticed

| Field | |
| --- | --- |
| Module | Non-functional |
| User role | QA with server access |
| Type | Monitoring |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. |
| Test data | As in the steps |
| Requirements | REQ-NFR-02 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Stop the API, fill the test disk, let a backup fail. | Health check, logs and System Status show each; someone is told by the agreed way. |
