-- Read-only checks for section 10. Run them on a test copy; a query that finds nothing has passed, except DB-09.
-- DB-01 Unique values that differ only in case or spaces, which the unique indexes let through
SELECT 'MRN' AS what, lower(trim("MedicalRecordNumber")) AS value, count(*) FROM "Patients" GROUP BY 2 HAVING count(*) > 1
UNION ALL SELECT 'Username', lower(trim("Username")), count(*) FROM "Users" GROUP BY 2 HAVING count(*) > 1
UNION ALL SELECT 'Item code', lower(trim("Code")), count(*) FROM "InventoryItems" GROUP BY 2 HAVING count(*) > 1
UNION ALL SELECT 'Charge code', lower(trim("Code")), count(*) FROM "ChargeItems" GROUP BY 2 HAVING count(*) > 1
UNION ALL SELECT 'Claim number', lower(trim("ClaimNumber")), count(*) FROM "InsuranceClaims" GROUP BY 2 HAVING count(*) > 1;
-- DB-02 Impossible values
SELECT 'Patient name' AS what, "Id" FROM "Patients" WHERE trim("FirstName") = '' OR trim("LastName") = '' OR trim("MedicalRecordNumber") = ''
UNION ALL SELECT 'Birth date', "Id" FROM "Patients" WHERE "DateOfBirth" > now() OR "DateOfBirth" < '1900-01-01'
UNION ALL SELECT 'Charge price', "Id" FROM "ChargeItems" WHERE "UnitPrice" < 0
UNION ALL SELECT 'Stock item', "Id" FROM "InventoryItems" WHERE "ReorderLevel" < 0 OR "UnitCost" < 0 OR "CurrentStock" < 0
UNION ALL SELECT 'Order line', "Id" FROM "PurchaseOrderLines" WHERE "QuantityOrdered" <= 0 OR "UnitCost" < 0 OR "QuantityReceived" > "QuantityOrdered"
UNION ALL SELECT 'Salary', "Id" FROM "EmployeeRecords" WHERE "Salary" < 0
UNION ALL SELECT 'Prescription', "Id" FROM "Prescriptions" WHERE trim("Dose") = '' OR "DurationDays" < 0
UNION ALL SELECT 'Vitals', "Id" FROM "VitalSigns" WHERE "TemperatureCelsius" NOT BETWEEN 20 AND 45 OR "HeartRateBpm" NOT BETWEEN 0 AND 350;
-- DB-03 Foreign keys that are missing or not checked, and references without a foreign key
SELECT conrelid::regclass::text AS what, conname::text AS id FROM pg_constraint WHERE contype = 'f' AND NOT convalidated
UNION ALL SELECT 'VisitCharges without encounter', c."Id"::text FROM "VisitCharges" c LEFT JOIN "ClinicalEncounters" e ON e."Id" = c."EncounterId" WHERE c."EncounterId" IS NOT NULL AND e."Id" IS NULL
UNION ALL SELECT 'Doses without prescription', d."Id"::text FROM "MedicationDoses" d LEFT JOIN "Prescriptions" p ON p."Id" = d."PrescriptionId" WHERE p."Id" IS NULL;
-- DB-04 One patient through the whole chain
SELECT 'LabOrder' AS what, x."Id" FROM "LabOrders" x JOIN "ClinicalEncounters" e ON e."Id" = x."EncounterId" WHERE x."PatientId" <> e."PatientId"
UNION ALL SELECT 'Imaging', x."Id" FROM "ImagingRequests" x JOIN "ClinicalEncounters" e ON e."Id" = x."EncounterId" WHERE x."PatientId" <> e."PatientId"
UNION ALL SELECT 'Prescription', x."Id" FROM "Prescriptions" x JOIN "ClinicalEncounters" e ON e."Id" = x."EncounterId" WHERE x."PatientId" <> e."PatientId"
UNION ALL SELECT 'Invoice', x."Id" FROM "Invoices" x JOIN "ClinicalEncounters" e ON e."Id" = x."EncounterId" WHERE x."PatientId" <> e."PatientId"
UNION ALL SELECT 'Admission', x."Id" FROM "Admissions" x JOIN "ClinicalEncounters" e ON e."Id" = x."EncounterId" WHERE x."PatientId" <> e."PatientId"
UNION ALL SELECT 'Encounter', e."Id" FROM "ClinicalEncounters" e JOIN "Appointments" a ON a."Id" = e."AppointmentId" WHERE a."PatientId" <> e."PatientId"
UNION ALL SELECT 'Claim', c."Id" FROM "InsuranceClaims" c JOIN "Invoices" i ON i."Id" = c."InvoiceId" JOIN "PatientInsurances" p ON p."Id" = c."PatientInsuranceId" WHERE i."PatientId" <> p."PatientId";
-- DB-05 Results of parallel work. Walk-ins may overlap on purpose, so they are left out.
SELECT 'Doctor overlap' AS what, a."Id" FROM "Appointments" a JOIN "Appointments" b ON a."DoctorUserId" = b."DoctorUserId" AND a."Id" < b."Id"
  AND a."ScheduledAtUtc" < b."ScheduledAtUtc" + b."DurationMinutes" * interval '1 minute' AND b."ScheduledAtUtc" < a."ScheduledAtUtc" + a."DurationMinutes" * interval '1 minute'
  WHERE a."Status" NOT IN ('Cancelled','NoShow','Completed') AND b."Status" NOT IN ('Cancelled','NoShow','Completed') AND NOT a."IsWalkIn" AND NOT b."IsWalkIn"
UNION ALL SELECT 'Bed with two patients', "BedId" FROM "BedAllocations" WHERE "DischargedAtUtc" IS NULL GROUP BY "BedId" HAVING count(*) > 1
UNION ALL SELECT 'Patient in two beds', "PatientId" FROM "BedAllocations" WHERE "DischargedAtUtc" IS NULL GROUP BY "PatientId" HAVING count(*) > 1
UNION ALL SELECT 'Two open encounters', "AppointmentId" FROM "ClinicalEncounters" WHERE NOT "IsClosed" AND "AppointmentId" IS NOT NULL GROUP BY "AppointmentId" HAVING count(*) > 1
UNION ALL SELECT 'Overpaid', "Id" FROM "Invoices" WHERE "PaidAmount" > "TotalAmount"
UNION ALL SELECT 'Negative stock', "Id" FROM "InventoryItems" WHERE "CurrentStock" < 0;
-- DB-06 Invoice amounts
WITH l AS (SELECT "InvoiceId", sum("TotalPrice") AS t FROM "InvoiceLineItems" GROUP BY 1), p AS (SELECT "InvoiceId", sum("Amount") AS t FROM "Payments" GROUP BY 1),
     a AS (SELECT "InvoiceId", sum("Amount") AS t FROM "PaymentAdjustments" GROUP BY 1)
SELECT i."InvoiceNumber", i."Status", i."TotalAmount", i."PaidAmount" FROM "Invoices" i LEFT JOIN l ON l."InvoiceId" = i."Id" LEFT JOIN p ON p."InvoiceId" = i."Id" LEFT JOIN a ON a."InvoiceId" = i."Id"
WHERE i."TotalAmount" <> coalesce(l.t, 0) - i."DiscountAmount" + i."TaxAmount" OR i."PaidAmount" <> coalesce(p.t, 0) + coalesce(a.t, 0)
   OR (i."Status" = 'Paid' AND i."PaidAmount" < i."TotalAmount" - i."CreditedAmount") OR (i."Status" = 'Issued' AND i."PaidAmount" > 0);
-- DB-07 Work dated after the encounter was closed
SELECT 'LabOrder' AS what, x."Id" FROM "LabOrders" x JOIN "ClinicalEncounters" e ON e."Id" = x."EncounterId" WHERE e."IsClosed" AND x."OrderedAtUtc" > e."EndedAtUtc"
UNION ALL SELECT 'Prescription', x."Id" FROM "Prescriptions" x JOIN "ClinicalEncounters" e ON e."Id" = x."EncounterId" WHERE e."IsClosed" AND x."PrescribedAtUtc" > e."EndedAtUtc"
UNION ALL SELECT 'Diagnosis', x."Id" FROM "Diagnoses" x JOIN "ClinicalEncounters" e ON e."Id" = x."EncounterId" WHERE e."IsClosed" AND x."CreatedAtUtc" > e."EndedAtUtc";
-- DB-08 State and content
SELECT 'Resulted without result' AS what, o."Id" FROM "LabOrders" o WHERE o."Status" = 'Resulted' AND NOT EXISTS (SELECT 1 FROM "LabResults" r WHERE r."OrderId" = o."Id")
UNION ALL SELECT 'Result on a wrong state', o."Id" FROM "LabOrders" o WHERE o."Status" IN ('Ordered','Collected','Cancelled') AND EXISTS (SELECT 1 FROM "LabResults" r WHERE r."OrderId" = o."Id")
UNION ALL SELECT 'Imaging state', q."Id" FROM "ImagingRequests" q WHERE (q."Status" = 'Reported') <> EXISTS (SELECT 1 FROM "ImagingReports" r WHERE r."RequestId" = q."Id") OR q."Status" NOT IN ('Requested','Scheduled','Acquired','Reported','Cancelled')
UNION ALL SELECT 'Dispensed without time', "Id" FROM "Prescriptions" WHERE "Status" = 'Dispensed' AND "DispensedAtUtc" IS NULL
UNION ALL SELECT 'Bed state', b."Id" FROM "Beds" b WHERE (b."Status" = 'Occupied') <> EXISTS (SELECT 1 FROM "BedAllocations" a WHERE a."BedId" = b."Id" AND a."DischargedAtUtc" IS NULL)
UNION ALL SELECT 'Patient in an inactive ward', a."Id" FROM "BedAllocations" a JOIN "Beds" b ON b."Id" = a."BedId" JOIN "Wards" w ON w."Id" = b."WardId" WHERE a."DischargedAtUtc" IS NULL AND NOT w."IsActive";
-- DB-09 Figures for comparison with the reports (this one returns numbers; add dates in the hospital's time zone as needed)
SELECT 'Patients' AS what, count(*)::numeric AS value FROM "Patients"
UNION ALL SELECT 'Payments received', coalesce(sum("Amount"), 0) FROM "Payments"
UNION ALL SELECT 'Refunded and reversed', coalesce(-sum("Amount"), 0) FROM "PaymentAdjustments"
UNION ALL SELECT 'Occupied beds', count(*) FROM "BedAllocations" WHERE "DischargedAtUtc" IS NULL
UNION ALL SELECT 'Open balance', coalesce(sum("TotalAmount" - "CreditedAmount" - "PaidAmount"), 0) FROM "Invoices" WHERE "Status" IN ('Issued','PartiallyPaid','Overdue')
UNION ALL SELECT 'Low stock items', count(*) FROM "InventoryItems" WHERE "IsActive" AND "CurrentStock" <= "ReorderLevel";
-- DB-10 Stock and its history
SELECT i."Code", i."CurrentStock", t."StockAfter" FROM "InventoryItems" i
  JOIN LATERAL (SELECT "StockAfter" FROM "StockTransactions" s WHERE s."ItemId" = i."Id" ORDER BY "TransactedAtUtc" DESC LIMIT 1) t ON true WHERE t."StockAfter" <> i."CurrentStock"
UNION ALL SELECT i."Code", i."CurrentStock", sum(b."Quantity") FROM "InventoryItems" i JOIN "StockBatches" b ON b."ItemId" = i."Id" GROUP BY i."Id" HAVING sum(b."Quantity") > i."CurrentStock";
