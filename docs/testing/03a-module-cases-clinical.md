# Module cases: reception and clinical work (section 6, part 1 of 3)

[Contents](README.md)

## 6. Module-based functional test cases

### Patient management

<a id="pat-001"></a>
#### PAT-001 · Register a new patient with all details

| Field | |
| --- | --- |
| Module | Patients |
| User role | Receptionist |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). TP-01 is not in the system. |
| Test data | TP-01; gender Female, phone, blood group O+, address, known allergies "None known", next of kin "Tapiwa Testperson, sibling" |
| Requirements | REQ-PAT-01 |
| Related cases | E2E-01 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open /patients and choose New Patient. | The form opens with the MRN, name, birth date, contact and next-of-kin fields. |
| 2 | Enter the data of TP-01 and choose Save Patient. | The patient list opens and shows Tariro Testperson with MRN QA-1001. |
| 3 | Open the patient. | Every value is as entered, including allergies and next of kin. |
| 4 | As Admin, open /audit and filter on Patient, Created. | One entry with the time and qa.reception. |

<a id="pat-002"></a>
#### PAT-002 · Register with only the compulsory fields

| Field | |
| --- | --- |
| Module | Patients |
| User role | Receptionist |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | MRN QA-1020, Mina Minimum, 2 Feb 2000, mina@example.test |
| Requirements | REQ-PAT-01 |
| Related cases | PAT-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Save a patient with only the MRN, first name, last name, birth date and email. | The patient is saved; empty optional fields show as not recorded, not as errors. |
| 2 | Repeat with each compulsory field empty in turn. | The form stays open, names the missing field and keeps the other values. |

<a id="pat-003"></a>
#### PAT-003 · Refuse a second patient with the same MRN

| Field | |
| --- | --- |
| Module | Patients |
| User role | Receptionist |
| Type | Negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). TP-02 exists with MRN QA-1002. |
| Test data | MRN QA-1002, other name and birth date |
| Requirements | REQ-PAT-02 |
| Related cases | DAT-01 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Save a new patient with MRN QA-1002. | The form stays open and says that this MRN is already in use. |
| 2 | Search for QA-1002. | Only Blessing Sample is found, unchanged. |

<a id="pat-004"></a>
#### PAT-004 · Notice a duplicate person registered under another MRN

| Field | |
| --- | --- |
| Module | Patients |
| User role | Receptionist |
| Type | Negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). TP-02 exists. |
| Test data | TP-03 |
| Requirements | REQ-PAT-08 |
| Related cases | PAT-011 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Before registering, search for "Blessing Sample". | TP-02 is found with birth date and phone, so the duplicate is seen by hand. |
| 2 | Register TP-03 anyway. | Recommended: a warning shows TP-02 and asks for a decision. Today no warning exists; record the result for the owner of REQ-PAT-08. |

<a id="pat-005"></a>
#### PAT-005 · Refuse impossible personal data in the form

| Field | |
| --- | --- |
| Module | Patients |
| User role | Receptionist |
| Type | Negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | Birth date tomorrow; birth date 1 Jan 1800; email "blessing"; first name of three spaces; MRN of 33 characters |
| Requirements | REQ-PAT-03 |
| Related cases | PAT-002, DAT-02 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Enter each wrong value in turn and save. | Each is refused at its field with a clear message; no patient is created. |
| 2 | Open /patients. | The list opens normally. |

<a id="pat-006"></a>
#### PAT-006 · Find a patient by name, part of a name and MRN

| Field | |
| --- | --- |
| Module | Patients |
| User role | Receptionist |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). TP-01 to TP-14 exist, with 30 or more other patients. |
| Test data | As in the steps |
| Requirements | REQ-PAT-04 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Search "Sample". | Blessing Sample is listed; the case of the letters does not matter. |
| 2 | Search "QA-1002". | Exactly TP-02. |
| 3 | Search "zzzz". | A message that nothing was found, no error. |
| 4 | Clear the search and go to the next page and back. | Pages do not repeat or skip patients; the total stays the same. |

<a id="pat-007"></a>
#### PAT-007 · Correct contact details and next of kin

| Field | |
| --- | --- |
| Module | Patients |
| User role | Receptionist |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). TP-02 exists. |
| Test data | New phone, new address, next of kin "Memory Sample, mother" |
| Requirements | REQ-PAT-05 |
| Related cases | PAT-008 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open TP-02, choose Edit, change the values and save. | The patient page shows the new values. |
| 2 | Open a new appointment form and choose TP-02. | The new phone is used wherever the phone is shown. |
| 3 | As Admin open the audit entry. | Old and new values and the user are recorded. |

<a id="pat-008"></a>
#### PAT-008 · Two people edit the same patient at once

| Field | |
| --- | --- |
| Module | Patients |
| User role | Receptionist, Nurse |
| Type | Concurrency |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist), qa.nurse (Nurse). TP-02 is open in edit in two browsers. |
| Test data | As in the steps |
| Requirements | REQ-PAT-05 |
| Related cases | DAT-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Reception changes the phone and saves. | Saved. |
| 2 | The nurse, with the older form, changes the allergies and saves. | Either both changes are kept, or the nurse is told that the record changed. The phone is not silently set back. Record which happens and have it confirmed. |

<a id="pat-009"></a>
#### PAT-009 · Record an allergy and see it where it matters

| Field | |
| --- | --- |
| Module | Patients |
| User role | Doctor, Pharmacist |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor), qa.pharm (Pharmacist). TP-10 exists without an allergy. |
| Test data | "Penicillin - rash" |
| Requirements | REQ-PAT-05 |
| Related cases | PHA-011 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Edit TP-10, enter the allergy and a chronic condition, save. | Both show on the patient page. |
| 2 | Open the consultation page of TP-10. | The allergy is visible while ordering. |
| 3 | As pharmacist open a prescription of TP-10 for dispensing. | The allergy is visible there too. If not, report it. |

<a id="pat-010"></a>
#### PAT-010 · Patient page and timeline show the right records for each role

| Field | |
| --- | --- |
| Module | Patients |
| User role | Doctor, Nurse, Receptionist |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor), qa.nurse (Nurse), qa.reception (Receptionist). TP-02 has an appointment, encounter, prescription, lab result, imaging report and paid invoice. |
| Test data | As in the steps |
| Requirements | REQ-PAT-07 |
| Related cases | SEC-10 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | As doctor open TP-02 and Timeline. | All record types are listed in time order. |
| 2 | As nurse open the same page. | Appointments, encounters, lab and imaging, but no prescriptions or invoices. |
| 3 | As receptionist open the same page. | Appointments, arrivals and billing only; no clinical content. |
| 4 | Filter the timeline by type and dates. | Only matching events, "Show older events" continues without repeats. |

<a id="pat-011"></a>
#### PAT-011 · Confirm how duplicate records are resolved

| Field | |
| --- | --- |
| Module | Patients |
| User role | Admin |
| Type | Gap |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). TP-02 and TP-03 both exist, each with one appointment. |
| Test data | As in the steps |
| Requirements | REQ-PAT-09 |
| Related cases | PAT-004 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look for a function to merge the two records. | None exists. Do not test by editing the database. |
| 2 | Agree with the product owner on a manual rule: which record is kept and how the other is marked. | The decision is written down, and open question Q-03 is closed or turned into a change request. |

<a id="pat-012"></a>
#### PAT-012 · A patient with history cannot be deleted

| Field | |
| --- | --- |
| Module | Patients |
| User role | Admin |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). TP-02 has at least one appointment. |
| Test data | As in the steps |
| Requirements | REQ-PAT-06 |
| Related cases | DAT-05 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open Edit for TP-02 and choose Delete Patient, then Delete. | A message says that the patient has records and cannot be deleted; no server error page. |
| 2 | Open TP-02 again. | The patient and every record are still there. |

<a id="pat-013"></a>
#### PAT-013 · Delete a patient registered by mistake

| Field | |
| --- | --- |
| Module | Patients |
| User role | Admin |
| Type | Functional |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). Patient QA-1020 exists without any record. |
| Test data | As in the steps |
| Requirements | REQ-PAT-06 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Delete the patient and confirm. | The patient is gone from the list and from patient pickers. |
| 2 | Open the old address of the patient. | Not found page. |
| 3 | Open the audit log. | A Deleted entry with the user. |

<a id="pat-014"></a>
#### PAT-014 · A deceased patient is not booked or admitted

| Field | |
| --- | --- |
| Module | Patients |
| User role | Admin |
| Type | Gap |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). TP-13's last stay ended with type Died. |
| Test data | As in the steps |
| Requirements | REQ-PAT-10 |
| Related cases | NEG-22 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | As receptionist try to book TP-13 for tomorrow. | Recommended: refused, or at least a warning. Record the actual result. |
| 2 | As doctor try to admit TP-13. | Same. |

<a id="pat-015"></a>
#### PAT-015 · Register an emergency patient whose identity is unknown

| Field | |
| --- | --- |
| Module | Patients |
| User role | Receptionist |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | TP-04, estimated birth date, email of the hospital's test mailbox |
| Requirements | REQ-PAT-11 |
| Related cases | E2E-03 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Register TP-04 with the agreed placeholder values. | Saved in less than one minute of typing. The need to enter a birth date and an email is recorded as a finding for REQ-PAT-11. |
| 2 | After care, edit the name, birth date and contact data. | The same record, with all care entries, now shows the real identity. |

<a id="pat-016"></a>
#### PAT-016 · Choose how the patient may be contacted

| Field | |
| --- | --- |
| Module | Patients |
| User role | Patient, Receptionist |
| Type | Functional |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.patient (Patient), qa.reception (Receptionist). TP-02 with email and phone. |
| Test data | As in the steps |
| Requirements | REQ-PAT-05, REQ-MSG-01 |
| Related cases | MSG-004 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | In Edit, switch off "By email" and "By text message" and save. | Saved. |
| 2 | Book an appointment for TP-02. | No email or text is queued for this patient; the message list shows none as Sent. |


### Appointments

<a id="apt-001"></a>
#### APT-001 · Book an appointment in a free slot

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Receptionist |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). qa.doctor works Monday to Friday 08:00–16:00. |
| Test data | TP-02, qa.doctor, next working day 09:00–09:30, type Consultation, reason "Headache" |
| Requirements | REQ-APT-01 |
| Related cases | E2E-01 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open /appointments/create, choose patient, doctor and day. | The free times of the doctor are offered. |
| 2 | Choose 09:00 and Book Appointment. | The appointment is Scheduled with the right local time. |
| 3 | Open the calendar. | It is shown once, in the doctor's column, at 09:00. |
| 4 | As qa.doctor open /appointments. | The appointment is listed. |

<a id="apt-002"></a>
#### APT-002 · Refuse an overlap for the doctor

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Receptionist |
| Type | Negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). APT-001 done. |
| Test data | TP-08, qa.doctor, same day 09:15 |
| Requirements | REQ-APT-02 |
| Related cases | NEG-01 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Book the time. | "The doctor already has an appointment from … to …"; nothing is saved. |
| 2 | Book 09:30 instead. | Saved: one ends when the next begins. |

<a id="apt-003"></a>
#### APT-003 · Refuse an overlap for the patient with another doctor

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Receptionist |
| Type | Negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). TP-02 has 09:00–09:30 with qa.doctor. |
| Test data | TP-02, qa.doctor2, 09:15 |
| Requirements | REQ-APT-02 |
| Related cases | APT-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Book the time. | "The patient already has an appointment from … to …"; nothing is saved. |

<a id="apt-004"></a>
#### APT-004 · Duration and date limits

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Receptionist |
| Type | Boundary |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | Durations 4, 5, 480, 481 minutes; starts 1 hour ago, in 5 years minus a day, in 5 years plus a day |
| Requirements | REQ-APT-01 |
| Related cases | APT-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Book each duration for a free day. | 4 and 481 are refused with "Choose a duration between 5 and 480 minutes."; 5 and 480 are saved. |
| 2 | Book each date. | The past is refused with "Choose a date and time in the future."; the later one beyond 5 years with "Choose a date within the next 5 years." |

<a id="apt-005"></a>
#### APT-005 · Refuse a booking while the doctor is away

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Receptionist |
| Type | Negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). qa.doctor has leave on day D and a break 12:00–13:00 every day. |
| Test data | As in the steps |
| Requirements | REQ-APT-03, REQ-SCH-02 |
| Related cases | SCH-003 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Book day D 09:00. | "The doctor is on leave."; not saved. |
| 2 | Book another day at 12:15. | Refused: the doctor is not available then. |
| 3 | Book another day at 18:00. | "The doctor does not work at this time." |
| 4 | Choose qa.doctor3 (inactive). | Not offered in the list; through the API refused with "Choose a doctor from the list." |

<a id="apt-006"></a>
#### APT-006 · Reschedule an appointment

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Receptionist |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). TP-02 is booked with qa.doctor tomorrow 09:00. |
| Test data | As in the steps |
| Requirements | REQ-APT-01, REQ-APT-08 |
| Related cases | MSG-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open the appointment, choose Reschedule, set 10:00 and save. | The new time shows in list and calendar. |
| 2 | Try to book TP-08 at 09:00. | Accepted: the old slot is free. |
| 3 | Open the message list as Admin. | A change notice is queued when the patient agreed to emails; the reminder follows the new time. |

<a id="apt-007"></a>
#### APT-007 · Cancel an appointment with a reason

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Receptionist |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). TP-08 is booked tomorrow 11:00. |
| Test data | As in the steps |
| Requirements | REQ-APT-07 |
| Related cases | APT-008 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Choose Cancel without a reason. | "Give a reason for this change." |
| 2 | Enter "Patient called" and confirm. | Cancelled, with the reason in the history. |
| 3 | Book another patient at 11:00. | Accepted. |
| 4 | Look for a way to reopen the cancelled one. | None; it cannot be edited. |

<a id="apt-008"></a>
#### APT-008 · Record a no-show and reinstate it

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Receptionist |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). Today's appointment of TP-02 is Confirmed and its time has passed. |
| Test data | As in the steps |
| Requirements | REQ-APT-04, REQ-APT-07 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Mark No-show. | Status NoShow; the visit leaves the reception's waiting list. |
| 2 | The patient arrives late. Reinstate with the reason "Arrived late". | Status Scheduled, the history shows both changes. |
| 3 | Try to reinstate a no-show of two days ago. | Refused. |

<a id="apt-009"></a>
#### APT-009 · Every permitted transition works for the permitted roles

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Receptionist, Nurse, Doctor |
| Type | State transition |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist), qa.nurse (Nurse), qa.doctor (Doctor). One appointment for each row of the transition table in section 3. |
| Test data | As in the steps |
| Requirements | REQ-APT-04 |
| Related cases | E2E-01, NEG-12 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | For each row and each permitted role, make the change on the board or appointment page. | The status changes, and the page offers only the actions allowed next. |
| 2 | Where the table marks a reason, leave it empty first. | Refused with "Give a reason for this change." |
| 3 | For each row, use a role that is not listed (API PATCH /api/appointments/{id}/status). | 403 "Your role cannot make this change."; status unchanged. |

<a id="apt-010"></a>
#### APT-010 · A visit of another day cannot be checked in

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Receptionist |
| Type | Negative |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). TP-02 is booked in 5 days. |
| Test data | As in the steps |
| Requirements | REQ-APT-05 |
| Related cases | REC-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Choose Check in. | "This appointment is on … Move it to today first."; status unchanged. |

<a id="apt-011"></a>
#### APT-011 · Overlap report

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Admin |
| Type | Functional |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). A clean database. |
| Test data | As in the steps |
| Requirements | REQ-APT-02 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open /appointments/overlaps. | No overlaps are listed. |
| 2 | As Receptionist open the address. | Forbidden page. |

<a id="apt-012"></a>
#### APT-012 · Book a follow-up from the consultation

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Doctor |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). TP-02's consultation with qa.doctor is in progress. |
| Test data | As in the steps |
| Requirements | REQ-APT-01 |
| Related cases | E2E-01 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | On the consultation page choose Book a follow-up. | The form is filled with the patient and doctor. |
| 2 | Save in 14 days at 09:00. | Saved; it shows in the patient's timeline and the current visit is unchanged. |

<a id="apt-013"></a>
#### APT-013 · Appointment deletion

| Field | |
| --- | --- |
| Module | Appointments |
| User role | Admin |
| Type | Negative |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). One appointment that never took place, one completed. |
| Test data | As in the steps |
| Requirements | REQ-APT-09 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Delete the first (API DELETE /api/appointments/{id}). | 204; it is gone. |
| 2 | Delete the completed one. | 409 "This visit took place and stays on record, so it cannot be deleted." |


### Doctor schedules

<a id="sch-001"></a>
#### SCH-001 · Set weekly hours for a doctor

| Field | |
| --- | --- |
| Module | Doctor schedules |
| User role | Admin |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | qa.doctor2, Monday 08:00–12:00 and 13:00–16:00, slot 20 minutes |
| Requirements | REQ-SCH-01 |
| Related cases | APT-005 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | In /schedules open the doctor, choose Weekly hours, enter Monday and copy it to Tuesday–Friday. | Five days are filled. |
| 2 | Save, then open the free times of next Monday. | Slots every 20 minutes, none between 12:00 and 13:00. |

<a id="sch-002"></a>
#### SCH-002 · Refuse impossible hours

| Field | |
| --- | --- |
| Module | Doctor schedules |
| User role | Admin |
| Type | Boundary |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | 12:00–11:00; 08:00–12:00 with 11:00–13:00; slot 4 and 241 minutes; last day before first day |
| Requirements | REQ-SCH-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Save each. | Each is refused with the reason; the earlier hours stay. |

<a id="sch-003"></a>
#### SCH-003 · Doctor falls ill: enter leave and reschedule the patients

| Field | |
| --- | --- |
| Module | Doctor schedules |
| User role | Receptionist |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). qa.doctor has three appointments tomorrow. |
| Test data | As in the steps |
| Requirements | REQ-SCH-01, REQ-SCH-02 |
| Related cases | INT-14 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | In the doctor's schedule enter a date change "leave" for tomorrow and save. | Saved, and the three affected appointments are shown. |
| 2 | Open /schedules/affected. | The same three. |
| 3 | Reschedule each to qa.doctor2 or another day. | The list becomes empty; each patient has one active appointment. |

<a id="sch-004"></a>
#### SCH-004 · A doctor changes only their own hours

| Field | |
| --- | --- |
| Module | Doctor schedules |
| User role | Doctor |
| Type | Permission |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | As in the steps |
| Requirements | REQ-SCH-01 |
| Related cases | SEC-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | As qa.doctor change the own Wednesday to 08:00–10:00. | Saved. |
| 2 | Send POST /api/doctor-schedules/{id of qa.doctor2}/schedules with the doctor's token. | 403; qa.doctor2's hours are unchanged. |

<a id="sch-005"></a>
#### SCH-005 · Calendar feed link

| Field | |
| --- | --- |
| Module | Doctor schedules |
| User role | Doctor |
| Type | Security |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | As in the steps |
| Requirements | REQ-SCH-03 |
| Related cases | SEC-19 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | In Calendar sync choose Create link and open it in a private browser window. | An iCalendar file of the doctor's own appointments, without clinical notes. |
| 2 | Choose Replace link and open the old address. | It no longer works; the new one does. |
| 3 | Choose Turn off and open the new address. | It no longer works. |


### Reception and arrival

<a id="rec-001"></a>
#### REC-001 · Check in a booked patient

| Field | |
| --- | --- |
| Module | Reception |
| User role | Receptionist |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). TP-02 has a Confirmed appointment today. |
| Test data | As in the steps |
| Requirements | REQ-REC-02, REQ-APT-04 |
| Related cases | E2E-01 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | On /reception find TP-02 and choose Check in. | Status CheckedIn with arrival time and queue number. |
| 2 | As nurse open /triage. | TP-02 is waiting, once. |
| 3 | Repeat Check in from a second browser with the older page. | "This appointment is already checked in…"; the queue number is unchanged. |

<a id="rec-002"></a>
#### REC-002 · Register and check in a walk-in

| Field | |
| --- | --- |
| Module | Reception |
| User role | Receptionist |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). |
| Test data | TP-01, qa.doctor, reason "Fever" |
| Requirements | REQ-REC-01 |
| Related cases | E2E-02 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | On /reception choose Register new patient, save TP-01, return and choose Walk-in. | The dialog opens. |
| 2 | Choose TP-01, qa.doctor and Check in. | A visit of today, CheckedIn, with the next queue number. |
| 3 | Choose the same patient and doctor again. | "This patient already has a visit with this doctor today at … Use that one." |

<a id="rec-003"></a>
#### REC-003 · Queue numbers are unique and start again each day

| Field | |
| --- | --- |
| Module | Reception |
| User role | Receptionist, Nurse |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist), qa.nurse (Nurse). |
| Test data | As in the steps |
| Requirements | REQ-REC-01 |
| Related cases | NEG-02 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Check in four walk-ins, two by reception and two by the nurse at the same moment. | Four different consecutive numbers. |
| 2 | On the next day check in one patient. | Number 1, by the hospital's own time zone. |

<a id="rec-004"></a>
#### REC-004 · Undo a wrong check-in

| Field | |
| --- | --- |
| Module | Reception |
| User role | Receptionist |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). TP-08 was checked in instead of TP-02. |
| Test data | As in the steps |
| Requirements | REQ-APT-04 |
| Related cases | REC-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Undo the check-in with the reason "Wrong patient". | TP-08 is Scheduled again and leaves the triage list. |
| 2 | Check in TP-02. | TP-02 is on the triage list. |

<a id="rec-005"></a>
#### REC-005 · The three boards agree

| Field | |
| --- | --- |
| Module | Reception |
| User role | Receptionist |
| Type | Integration |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.reception (Receptionist). Five visits in different states. |
| Test data | As in the steps |
| Requirements | REQ-REC-02 |
| Related cases | INT-02 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Keep /reception, /triage and /doctor-queue open in three browsers and move one visit through every state, refreshing each. | At each step the visit is in exactly one state, the same on all boards. |
| 2 | Filter by doctor and by date. | Only matching visits; counts match the rows. |

<a id="rec-006"></a>
#### REC-006 · Put an emergency patient ahead of the queue

| Field | |
| --- | --- |
| Module | Reception |
| User role | Nurse |
| Type | Gap |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). Three patients wait; TP-04 arrives as an emergency. |
| Test data | As in the steps |
| Requirements | REQ-REC-03, REQ-TRI-03 |
| Related cases | E2E-03 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Check in TP-04 and look for a priority setting. | None exists; order is by arrival. Record the finding for REQ-REC-03 and REQ-TRI-03. |
| 2 | Follow the agreed manual rule (call the doctor, nurse sends TP-04 on at once). | The doctor can start TP-04 first, whatever the queue number. |


### Triage

<a id="tri-001"></a>
#### TRI-001 · Triage with vitals

| Field | |
| --- | --- |
| Module | Triage |
| User role | Nurse |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). TP-02 is CheckedIn. |
| Test data | BP 128/82, temperature 38.4, heart rate 96, respiratory rate 18, SpO2 97, weight 70.5, height 172 |
| Requirements | REQ-TRI-01 |
| Related cases | E2E-01 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | On /triage take TP-02 into triage. | Status InTriage. |
| 2 | Record the vitals and save. | They show on the board; 38.4 is marked as high. |
| 3 | Send to the doctor. | WaitingForDoctor; TP-02 appears on qa.doctor's queue with the vitals. |

<a id="tri-002"></a>
#### TRI-002 · Limits of vitals

| Field | |
| --- | --- |
| Module | Triage |
| User role | Nurse |
| Type | Boundary |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). |
| Test data | Temperature 0, 60, 60.1; heart rate 500, 501; SpO2 100, 101; weight 700, 701; systolic 400, 401 |
| Requirements | REQ-TRI-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Save each value on its own. | 60, 500, 100, 700 and 400 are accepted; the others are refused with "Check the …" and the limit. Nothing is saved for a refused form. |

<a id="tri-003"></a>
#### TRI-003 · Ranges follow the patient's age

| Field | |
| --- | --- |
| Module | Triage |
| User role | Nurse |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). TP-09 (child) and TP-02 (adult) are in triage. |
| Test data | Heart rate 125 for both |
| Requirements | REQ-TRI-02 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Record the value for each. | It is marked high for the adult and not for the child. |

<a id="tri-004"></a>
#### TRI-004 · Correct vitals before the consultation

| Field | |
| --- | --- |
| Module | Triage |
| User role | Nurse |
| Type | Functional |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). TRI-001 done, visit not started. |
| Test data | As in the steps |
| Requirements | REQ-TRI-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open the vitals again. | The recorded values are filled in. |
| 2 | Change the temperature to 37.4 and save. | The board shows 37.4 without a mark. |
| 3 | Open the visit's vitals and the audit log. | One set for the visit; the log holds 38.4 and 37.4 with the nurse's name. |

<a id="tri-005"></a>
#### TRI-005 · Skip triage and go back, with a reason

| Field | |
| --- | --- |
| Module | Triage |
| User role | Nurse |
| Type | State transition |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). Two CheckedIn visits. |
| Test data | As in the steps |
| Requirements | REQ-APT-04 |
| Related cases | APT-009 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send the first directly to the doctor without a reason, then with "Repeat dressing only". | First refused, then accepted. |
| 2 | Send the second to triage and the doctor, then back to triage with a reason. | It returns to the triage list with its vitals. |


### Consultation and encounters

<a id="enc-001"></a>
#### ENC-001 · Start a consultation

| Field | |
| --- | --- |
| Module | Encounters |
| User role | Doctor |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). TP-02 is WaitingForDoctor for qa.doctor. |
| Test data | As in the steps |
| Requirements | REQ-ENC-01 |
| Related cases | E2E-01 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | On /doctor-queue start the visit. | InProgress; the consultation page shows reason, allergies and triage vitals. |
| 2 | Open the patient's encounters. | One open Outpatient encounter linked to the appointment. |
| 3 | Start it again from an older page. | A message that it is already in progress; still one encounter. |

<a id="enc-002"></a>
#### ENC-002 · Record notes and diagnoses

| Field | |
| --- | --- |
| Module | Encounters |
| User role | Doctor |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | Complaint "Fever for 3 days", findings, plan; diagnosis J06.9, Primary, "Acute upper respiratory infection" |
| Requirements | REQ-ENC-02 |
| Related cases | ENC-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Enter the notes and Save Notes. | Saved; they stay after a reload. |
| 2 | In Diagnoses & Full Encounter add the diagnosis. | Listed with code, type and description. |
| 3 | Add a diagnosis with an empty description. | Refused at the field. |

<a id="enc-003"></a>
#### ENC-003 · Complete the visit

| Field | |
| --- | --- |
| Module | Encounters |
| User role | Doctor |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). ENC-002 done; CONS-OUT is priced. |
| Test data | As in the steps |
| Requirements | REQ-ENC-04, REQ-BIL-05 |
| Related cases | INT-06 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Complete the visit. | Appointment Completed, encounter closed. |
| 2 | As accounts open the draft invoice of TP-02. | One line CONS-OUT of 50.00. |
| 3 | Complete it again from an older page. | Refused; still one line. |

<a id="enc-004"></a>
#### ENC-004 · A closed encounter is protected

| Field | |
| --- | --- |
| Module | Encounters |
| User role | Doctor |
| Type | Negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). ENC-003 done. |
| Test data | As in the steps |
| Requirements | REQ-ENC-03 |
| Related cases | DAT-10 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Edit the notes, add vitals and add a diagnosis (page and API). | "Cannot update a closed encounter." |
| 2 | Delete the diagnosis (API DELETE /api/encounters/{id}/diagnoses/{id}). | Refused; the diagnosis stays. |
| 3 | Order a lab test and prescribe for this encounter through the API. | Refused with a reason, or accepted only by a written rule for late orders. |

<a id="enc-005"></a>
#### ENC-005 · Nurse records vitals during the encounter

| Field | |
| --- | --- |
| Module | Encounters |
| User role | Nurse |
| Type | Functional |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.nurse (Nurse). Open encounter of TP-02. |
| Test data | As in the steps |
| Requirements | REQ-ENC-02, REQ-ENC-05 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Record a second set of vitals. | Listed with time and nurse; the first set stays. |
| 2 | Record temperature 99 and heart rate -5. | Refused. |

<a id="enc-006"></a>
#### ENC-006 · Open an encounter without an appointment

| Field | |
| --- | --- |
| Module | Encounters |
| User role | Doctor |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | TP-08, qa.doctor, Outpatient |
| Requirements | REQ-ENC-01, REQ-ENC-05 |
| Related cases | NEG-04 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open /encounters/create, choose the patient and save. | Open encounter; the doctor list has only active doctors. |
| 2 | Send the same through the API with a nurse as attending person. | Refused. |

<a id="enc-007"></a>
#### ENC-007 · Print the visit summary

| Field | |
| --- | --- |
| Module | Encounters |
| User role | Doctor |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). TP-02's encounter has notes, diagnosis, vitals, an order and a prescription. |
| Test data | As in the steps |
| Requirements | REQ-ENC-02, REQ-DOC-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Choose Summary to print. | Hospital details, patient, doctor, notes, diagnoses, vitals, orders and prescriptions, all as on screen; no menu in the print preview. |

<a id="enc-008"></a>
#### ENC-008 · Another doctor takes over the patient

| Field | |
| --- | --- |
| Module | Encounters |
| User role | Doctor |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). TP-02 waits for qa.doctor, who is called away. |
| Test data | As in the steps |
| Requirements | REQ-ENC-01 |
| Related cases | DAT-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | As qa.doctor2 find the visit and start it. | Allowed; the history shows who started it. |
| 2 | Check who is the attending doctor on the encounter. | It is clear who treated the patient. Record the actual name and confirm the rule (Q-07). |


### Laboratory

<a id="lab-001"></a>
#### LAB-001 · Order a panel from the consultation

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | Doctor |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). TP-02's visit is in progress; LAB-FBC is priced. |
| Test data | As in the steps |
| Requirements | REQ-LAB-01, REQ-BIL-05 |
| Related cases | E2E-06 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Choose FBC, priority Urgent, note "Fasting", and Order Lab Tests. | Order with status Ordered, signed by qa.doctor. |
| 2 | As qa.lab open /lab/orders. | The order shows with patient, panel, priority and note. |
| 3 | As accounts open the draft of the visit. | A line of 20.00 for the panel. |

<a id="lab-002"></a>
#### LAB-002 · Collect and enter results

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | LabTechnician |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | Haemoglobin 13.2 g/dL, 12–16, Normal; White cells 15.1 10⁹/L, 4–11, H |
| Requirements | REQ-LAB-02, REQ-LAB-03 |
| Related cases | LAB-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open the order and Mark Collected. | Collected, with time and person. |
| 2 | Enter both results. | Resulted; the high value is marked. |
| 3 | As doctor open /results. | The order waits for review. |

<a id="lab-003"></a>
#### LAB-003 · Review the result and act

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | Doctor |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | As in the steps |
| Requirements | REQ-RES-01 |
| Related cases | LAB-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open the result and Mark as reviewed. | Reviewed, with name and time; the count of results to review falls by one. |
| 2 | Mark it from a second browser. | "These results have already been reviewed." |

<a id="lab-004"></a>
#### LAB-004 · A later result needs a new review

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | LabTechnician, Doctor |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician), qa.doctor (Doctor). LAB-003 done. |
| Test data | As in the steps |
| Requirements | REQ-RES-01 |
| Related cases | LAB-006 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | As lab add "Platelets 90, L" to the order. | Saved with its own time. |
| 2 | As doctor open /results. | The order waits for review again. |

<a id="lab-005"></a>
#### LAB-005 · Protect the order of the laboratory steps

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | LabTechnician |
| Type | Negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). One Ordered order, one Resulted and reviewed. |
| Test data | As in the steps |
| Requirements | REQ-LAB-04 |
| Related cases | LAB-002, DAT-11 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Enter a result on the Ordered order (API). | Refused until the sample is collected. |
| 2 | Mark the Resulted order as collected again. | Refused; status and review stay. |
| 3 | Cancel the Resulted order. | "Cannot cancel an order that has already been resulted." |
| 4 | Send a result with flag "XX". | Refused. |

<a id="lab-006"></a>
#### LAB-006 · Correct a wrong result

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | LabTechnician |
| Type | Gap |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). Haemoglobin was typed as 3.2 instead of 13.2. |
| Test data | As in the steps |
| Requirements | REQ-LAB-06 |
| Related cases | LAB-004 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look for an amendment function. | None exists. |
| 2 | Add a second result 13.2 with a note, as the only way today. | Both values are visible with times. Confirm with the laboratory whether a doctor can tell which is valid (Q-05). |

<a id="lab-007"></a>
#### LAB-007 · Critical result

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | LabTechnician |
| Type | Gap |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). |
| Test data | Potassium 7.1 mmol/L, flag HH |
| Requirements | REQ-LAB-07 |
| Related cases | E2E-06 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Enter the result. | HH stands out on the lab page and in the doctor's results. |
| 2 | Look for a notification to the doctor and a confirmation. | None exists. Follow the manual phone rule and record who was told (Q-05). |

<a id="lab-008"></a>
#### LAB-008 · Reject a sample

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | LabTechnician |
| Type | Gap |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). Collected order with a haemolysed sample. |
| Test data | As in the steps |
| Requirements | REQ-LAB-05 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look for Reject sample and for labels. | None exists. |
| 2 | Agree on the workaround (doctor cancels and orders again). | The charge of the cancelled order is gone and the patient pays once. |

<a id="lab-009"></a>
#### LAB-009 · Cancel an order before results

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | Doctor |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). Priced order, status Ordered, invoice still Draft. |
| Test data | As in the steps |
| Requirements | REQ-LAB-02, REQ-BIL-06 |
| Related cases | INT-08 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Cancel the order. | Cancelled; its line leaves the draft. |
| 2 | As lab try to collect it. | Refused. |

<a id="lab-010"></a>
#### LAB-010 · Maintain lab panels

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | Admin |
| Type | Functional |
| Priority | Medium |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.admin (Admin). |
| Test data | Code CRP |
| Requirements | REQ-CFG-02 |
| Related cases | DAT-01 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Add panel CRP, then add the code again. | The first is saved; the second is refused with a readable message. |
| 2 | Deactivate OLDP and order it through the API. | Not offered in the form; refused by the API. |

<a id="lab-011"></a>
#### LAB-011 · Print the laboratory report

| Field | |
| --- | --- |
| Module | Laboratory |
| User role | LabTechnician |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.lab (LabTechnician). LAB-002 done. |
| Test data | As in the steps |
| Requirements | REQ-DOC-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Choose Report to print. | Patient, MRN, order, all analytes with range and flag, times, and the hospital's details. |


### Radiology and imaging

<a id="img-001"></a>
#### IMG-001 · Request imaging

| Field | |
| --- | --- |
| Module | Radiology |
| User role | Doctor |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | TP-02, XRay, Chest, indication "Cough 3 weeks" |
| Requirements | REQ-IMG-01 |
| Related cases | INT-05 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | On the consultation page choose Request Imaging. | Requested; it appears on qa.radio's list; a line of 80.00 is on the draft. |
| 2 | Request CT, which has no price. | Requested; the charge is on the list for accounts to decide. |

<a id="img-002"></a>
#### IMG-002 · Perform and report

| Field | |
| --- | --- |
| Module | Radiology |
| User role | Radiologist |
| Type | Functional |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | As in the steps |
| Requirements | REQ-IMG-01, REQ-IMG-02 |
| Related cases | IMG-001 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Set Scheduled, then Acquired. | Each status shows with the request. |
| 2 | Enter report and impression and submit. | Reported; the doctor sees it under results to review. |
| 3 | Submit a second report from an older page. | "A report already exists for this imaging request." |

<a id="img-003"></a>
#### IMG-003 · Refuse wrong states

| Field | |
| --- | --- |
| Module | Radiology |
| User role | Radiologist |
| Type | Negative |
| Priority | Critical |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). One Requested and one Reported request. |
| Test data | "Banana"; Reported without a report; Requested for the reported one; empty report text |
| Requirements | REQ-IMG-03 |
| Related cases | IMG-002 |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Send each through the API (PATCH status, POST report). | 400 or 409 each; the requests are unchanged. |

<a id="img-004"></a>
#### IMG-004 · Cancel a request

| Field | |
| --- | --- |
| Module | Radiology |
| User role | Doctor |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). One Requested, one Reported. |
| Test data | As in the steps |
| Requirements | REQ-IMG-02, REQ-BIL-06 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Cancel the first. | Cancelled; the charge leaves the draft. |
| 2 | Cancel the second. | Refused. |

<a id="img-005"></a>
#### IMG-005 · Review a report

| Field | |
| --- | --- |
| Module | Radiology |
| User role | Doctor |
| Type | Functional |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.doctor (Doctor). |
| Test data | As in the steps |
| Requirements | REQ-RES-01 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Open /results, kind imaging, and mark the report as reviewed. | Reviewed once, with name and time. |
| 2 | Print the report. | Report text and impression equal the screen. |

<a id="img-006"></a>
#### IMG-006 · Images, corrections and urgent findings

| Field | |
| --- | --- |
| Module | Radiology |
| User role | Radiologist |
| Type | Gap |
| Priority | High |
| Preconditions | Standard test data (section 13) is loaded. Signed in: qa.radio (Radiologist). |
| Test data | As in the steps |
| Requirements | REQ-IMG-04 |
| Related cases | – |
| Actual result | |
| Status | Not Run |

| Step | Action | Expected result |
| ---: | --- | --- |
| 1 | Look for image upload, a correction of a submitted report and an urgent alert. | None exists. Record how each is handled today (Q-05). |
