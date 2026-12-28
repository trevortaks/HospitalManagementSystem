namespace HospitalMS.Data.Extensions;

/// <summary>The tables of the inpatient workflow, shared by the schema script and the migrations. Existing bed allocations stay as they are.</summary>
internal static class InpatientSchema
{
    public static readonly string[] Admissions =
    [
        """
        CREATE TABLE IF NOT EXISTS "Admissions" (
            "Id" uuid NOT NULL,
            "PatientId" uuid NOT NULL,
            "EncounterId" uuid NOT NULL,
            "Status" character varying(30) NOT NULL,
            "Reason" character varying(500) NOT NULL,
            "AdmittedAtUtc" timestamp with time zone NOT NULL,
            "AdmittedByUserId" uuid NOT NULL,
            "DischargeType" character varying(50),
            "FinalDiagnosis" character varying(1000),
            "HospitalCourse" character varying(8000),
            "ConditionAtDischarge" character varying(1000),
            "DischargeMedication" character varying(4000),
            "FollowUp" character varying(2000),
            "ApprovedAtUtc" timestamp with time zone,
            "ApprovedByUserId" uuid,
            "LeftAtUtc" timestamp with time zone,
            "LeftRecordedByUserId" uuid,
            CONSTRAINT "PK_Admissions" PRIMARY KEY ("Id"),
            CONSTRAINT "FK_Admissions_Patient" FOREIGN KEY ("PatientId") REFERENCES "Patients" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "FK_Admissions_Encounter" FOREIGN KEY ("EncounterId") REFERENCES "ClinicalEncounters" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "FK_Admissions_AdmittedBy" FOREIGN KEY ("AdmittedByUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "FK_Admissions_ApprovedBy" FOREIGN KEY ("ApprovedByUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "FK_Admissions_LeftRecordedBy" FOREIGN KEY ("LeftRecordedByUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
        )
        """,
        """CREATE UNIQUE INDEX IF NOT EXISTS "UX_Admissions_EncounterId" ON "Admissions" ("EncounterId")""",
        """CREATE UNIQUE INDEX IF NOT EXISTS "UX_Admissions_PatientId_Current" ON "Admissions" ("PatientId") WHERE "LeftAtUtc" IS NULL""",
        """CREATE INDEX IF NOT EXISTS "IX_Admissions_PatientId" ON "Admissions" ("PatientId")""",
        """CREATE INDEX IF NOT EXISTS "IX_BedAllocations_EncounterId" ON "BedAllocations" ("EncounterId")""",
        """
        CREATE TABLE IF NOT EXISTS "AdmissionNotes" (
            "Id" uuid NOT NULL,
            "AdmissionId" uuid NOT NULL,
            "Kind" character varying(20) NOT NULL,
            "Text" character varying(4000) NOT NULL,
            "CreatedAtUtc" timestamp with time zone NOT NULL,
            "CreatedByUserId" uuid NOT NULL,
            CONSTRAINT "PK_AdmissionNotes" PRIMARY KEY ("Id"),
            CONSTRAINT "FK_AdmissionNotes_Admission" FOREIGN KEY ("AdmissionId") REFERENCES "Admissions" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "FK_AdmissionNotes_CreatedBy" FOREIGN KEY ("CreatedByUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
        )
        """,
        """CREATE INDEX IF NOT EXISTS "IX_AdmissionNotes_AdmissionId_CreatedAtUtc" ON "AdmissionNotes" ("AdmissionId", "CreatedAtUtc")""",
        """
        CREATE TABLE IF NOT EXISTS "MedicationSchedules" (
            "Id" uuid NOT NULL,
            "PrescriptionId" uuid NOT NULL,
            "Times" character varying(100) NOT NULL,
            "FromUtc" timestamp with time zone NOT NULL,
            "UntilUtc" timestamp with time zone,
            "CreatedByUserId" uuid NOT NULL,
            CONSTRAINT "PK_MedicationSchedules" PRIMARY KEY ("Id"),
            CONSTRAINT "FK_MedicationSchedules_Prescription" FOREIGN KEY ("PrescriptionId") REFERENCES "Prescriptions" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "FK_MedicationSchedules_CreatedBy" FOREIGN KEY ("CreatedByUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
        )
        """,
        """CREATE INDEX IF NOT EXISTS "IX_MedicationSchedules_PrescriptionId" ON "MedicationSchedules" ("PrescriptionId")""",
        """
        CREATE TABLE IF NOT EXISTS "MedicationDoses" (
            "Id" uuid NOT NULL,
            "PrescriptionId" uuid NOT NULL,
            "DueAtUtc" timestamp with time zone,
            "Status" character varying(20) NOT NULL,
            "HappenedAtUtc" timestamp with time zone NOT NULL,
            "Remark" character varying(500),
            "RecordedAtUtc" timestamp with time zone NOT NULL,
            "RecordedByUserId" uuid NOT NULL,
            "VoidedAtUtc" timestamp with time zone,
            "VoidedByUserId" uuid,
            "VoidReason" character varying(500),
            CONSTRAINT "PK_MedicationDoses" PRIMARY KEY ("Id"),
            CONSTRAINT "FK_MedicationDoses_Prescription" FOREIGN KEY ("PrescriptionId") REFERENCES "Prescriptions" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "FK_MedicationDoses_RecordedBy" FOREIGN KEY ("RecordedByUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "FK_MedicationDoses_VoidedBy" FOREIGN KEY ("VoidedByUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
        )
        """,
        """CREATE UNIQUE INDEX IF NOT EXISTS "UX_MedicationDoses_PrescriptionId_DueAtUtc" ON "MedicationDoses" ("PrescriptionId", "DueAtUtc") WHERE "VoidedAtUtc" IS NULL AND "DueAtUtc" IS NOT NULL""",
        """CREATE INDEX IF NOT EXISTS "IX_MedicationDoses_PrescriptionId" ON "MedicationDoses" ("PrescriptionId")"""
    ];
}
