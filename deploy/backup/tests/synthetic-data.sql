-- Invented records for test-recovery.sh. Never real people.
INSERT INTO "Users" ("Id", "Username", "Email", "Role", "IsActive", "CreatedAtUtc")
SELECT gen_random_uuid(), 'staff' || i, 'staff' || i || '@example.invalid', (ARRAY['Admin','Doctor','Nurse','AccountsManager'])[i], true, now() FROM generate_series(1, 4) i;
INSERT INTO "Patients" ("Id", "MedicalRecordNumber", "FirstName", "LastName", "DateOfBirth", "Email", "CreatedAtUtc", "Notes")
SELECT gen_random_uuid(), 'TEST-' || i, 'Synthetic' || i, E'O\'Example ü', now() - i * interval '10 days', 'p' || i || '@example.invalid', now(), repeat(md5(i::text), 20)
FROM generate_series(1, 2000) i;
INSERT INTO "ClinicalEncounters" ("Id", "PatientId", "AttendingDoctorId", "EncounterType", "StartedAtUtc", "CreatedAtUtc", "Assessment")
SELECT gen_random_uuid(), p."Id", (SELECT "Id" FROM "Users" WHERE "Role" = 'Doctor'), 'Outpatient', now(), now(), 'Synthetic assessment' FROM "Patients" p;
INSERT INTO "Medications" ("Id", "GenericName", "Form", "CreatedAtUtc") VALUES (gen_random_uuid(), 'Testocillin', 'Tablet', now());
INSERT INTO "Prescriptions" ("Id", "EncounterId", "PatientId", "PrescribedByUserId", "MedicationId", "Dose", "Frequency", "PrescribedAtUtc")
SELECT gen_random_uuid(), e."Id", e."PatientId", e."AttendingDoctorId", (SELECT "Id" FROM "Medications"), '1 tablet', 'Daily', now() FROM "ClinicalEncounters" e LIMIT 700;
INSERT INTO "ChargeItems" ("Id", "Code", "Description", "UnitPrice", "CreatedAtUtc") VALUES (gen_random_uuid(), 'CONS', 'Consultation', 12.34, now());
INSERT INTO "Invoices" ("Id", "InvoiceNumber", "PatientId", "EncounterId", "CreatedByUserId", "Status", "SubtotalAmount", "TotalAmount", "PaidAmount", "CreatedAtUtc", "UpdatedAtUtc")
SELECT gen_random_uuid(), 'TEST-INV-' || row_number() OVER (), e."PatientId", e."Id", (SELECT "Id" FROM "Users" WHERE "Role" = 'AccountsManager'), 'Paid', 12.34, 12.34, 12.34, now(), now()
FROM "ClinicalEncounters" e LIMIT 500;
INSERT INTO "InvoiceLineItems" ("Id", "InvoiceId", "ChargeItemId", "Description", "Quantity", "UnitPrice", "TotalPrice")
SELECT gen_random_uuid(), i."Id", (SELECT "Id" FROM "ChargeItems"), 'Consultation', 1, 12.34, 12.34 FROM "Invoices" i;
INSERT INTO "Payments" ("Id", "InvoiceId", "RecordedByUserId", "Amount", "Method", "PaidAtUtc")
SELECT gen_random_uuid(), i."Id", i."CreatedByUserId", 12.34, 'Cash', now() FROM "Invoices" i;
