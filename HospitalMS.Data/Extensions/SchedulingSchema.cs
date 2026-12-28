namespace HospitalMS.Data.Extensions;

/// <summary>
/// Tables for appointments and visits added after the first release. Each statement can run again. Both the
/// start of the API and the EF migrations use them. Only adds: existing rows are never changed.
/// </summary>
internal static class SchedulingSchema
{
    public static readonly string[] DoctorSchedules =
    [
        """
        CREATE TABLE IF NOT EXISTS "DoctorSchedules" (
            "Id" uuid NOT NULL,
            "DoctorUserId" uuid NOT NULL,
            "EffectiveFrom" date NOT NULL,
            "EffectiveTo" date,
            "SlotMinutes" integer NOT NULL DEFAULT 30,
            "IsActive" boolean NOT NULL DEFAULT TRUE,
            "CreatedAtUtc" timestamp with time zone NOT NULL,
            "UpdatedAtUtc" timestamp with time zone,
            CONSTRAINT "PK_DoctorSchedules" PRIMARY KEY ("Id"),
            CONSTRAINT "FK_DoctorSchedules_Doctor" FOREIGN KEY ("DoctorUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "CK_DoctorSchedules_Dates" CHECK ("EffectiveTo" IS NULL OR "EffectiveTo" >= "EffectiveFrom"),
            CONSTRAINT "CK_DoctorSchedules_Slot" CHECK ("SlotMinutes" BETWEEN 5 AND 240)
        )
        """,
        """CREATE INDEX IF NOT EXISTS "IX_DoctorSchedules_DoctorUserId" ON "DoctorSchedules" ("DoctorUserId")""",
        """
        CREATE TABLE IF NOT EXISTS "DoctorSchedulePeriods" (
            "Id" uuid NOT NULL,
            "ScheduleId" uuid NOT NULL,
            "DayOfWeek" integer NOT NULL,
            "Kind" character varying(10) NOT NULL,
            "StartMinute" integer NOT NULL,
            "EndMinute" integer NOT NULL,
            CONSTRAINT "PK_DoctorSchedulePeriods" PRIMARY KEY ("Id"),
            CONSTRAINT "FK_DoctorSchedulePeriods_Schedule" FOREIGN KEY ("ScheduleId") REFERENCES "DoctorSchedules" ("Id") ON DELETE CASCADE,
            CONSTRAINT "CK_DoctorSchedulePeriods_Times" CHECK ("DayOfWeek" BETWEEN 0 AND 6 AND "StartMinute" >= 0 AND "StartMinute" < "EndMinute" AND "EndMinute" <= 1440)
        )
        """,
        """CREATE INDEX IF NOT EXISTS "IX_DoctorSchedulePeriods_ScheduleId" ON "DoctorSchedulePeriods" ("ScheduleId")""",
        """
        CREATE TABLE IF NOT EXISTS "DoctorDateChanges" (
            "Id" uuid NOT NULL,
            "DoctorUserId" uuid NOT NULL,
            "StartDate" date NOT NULL,
            "EndDate" date NOT NULL,
            "Kind" character varying(20) NOT NULL,
            "StartMinute" integer,
            "EndMinute" integer,
            "Note" character varying(500),
            "CreatedByUserId" uuid NOT NULL,
            "CreatedAtUtc" timestamp with time zone NOT NULL,
            CONSTRAINT "PK_DoctorDateChanges" PRIMARY KEY ("Id"),
            CONSTRAINT "FK_DoctorDateChanges_Doctor" FOREIGN KEY ("DoctorUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "FK_DoctorDateChanges_CreatedBy" FOREIGN KEY ("CreatedByUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "CK_DoctorDateChanges_Dates" CHECK ("EndDate" >= "StartDate"),
            CONSTRAINT "CK_DoctorDateChanges_Times" CHECK (("StartMinute" IS NULL) = ("EndMinute" IS NULL)
                AND ("StartMinute" IS NULL OR ("StartMinute" >= 0 AND "StartMinute" < "EndMinute" AND "EndMinute" <= 1440)))
        )
        """,
        """CREATE INDEX IF NOT EXISTS "IX_DoctorDateChanges_DoctorUserId_StartDate" ON "DoctorDateChanges" ("DoctorUserId", "StartDate")""",
        // Checks for overlaps and the calendar both ask for one doctor, or one patient, in a range of time.
        """CREATE INDEX IF NOT EXISTS "IX_Appointments_DoctorUserId_ScheduledAtUtc" ON "Appointments" ("DoctorUserId", "ScheduledAtUtc")""",
        """CREATE INDEX IF NOT EXISTS "IX_Appointments_PatientId_ScheduledAtUtc" ON "Appointments" ("PatientId", "ScheduledAtUtc")"""
    ];

    public static readonly string[] VisitWorkflow =
    [
        """ALTER TABLE "Appointments" ADD COLUMN IF NOT EXISTS "ArrivedAtUtc" timestamp with time zone""",
        """ALTER TABLE "Appointments" ADD COLUMN IF NOT EXISTS "QueueNumber" integer""",
        """ALTER TABLE "Appointments" ADD COLUMN IF NOT EXISTS "IsWalkIn" boolean NOT NULL DEFAULT FALSE""",
        """CREATE INDEX IF NOT EXISTS "IX_Appointments_ArrivedAtUtc" ON "Appointments" ("ArrivedAtUtc")""",
        """
        CREATE TABLE IF NOT EXISTS "AppointmentStatusChanges" (
            "Id" uuid NOT NULL,
            "AppointmentId" uuid NOT NULL,
            "FromStatus" character varying(30),
            "ToStatus" character varying(30) NOT NULL,
            "ChangedAtUtc" timestamp with time zone NOT NULL,
            "ChangedByUserId" uuid NOT NULL,
            "Reason" character varying(500),
            CONSTRAINT "PK_AppointmentStatusChanges" PRIMARY KEY ("Id"),
            CONSTRAINT "FK_AppointmentStatusChanges_Appointment" FOREIGN KEY ("AppointmentId") REFERENCES "Appointments" ("Id") ON DELETE CASCADE,
            CONSTRAINT "FK_AppointmentStatusChanges_ChangedBy" FOREIGN KEY ("ChangedByUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
        )
        """,
        """CREATE INDEX IF NOT EXISTS "IX_AppointmentStatusChanges_AppointmentId_ChangedAtUtc" ON "AppointmentStatusChanges" ("AppointmentId", "ChangedAtUtc")""",
        """ALTER TABLE "LabOrders" ADD COLUMN IF NOT EXISTS "ReviewedAtUtc" timestamp with time zone""",
        """ALTER TABLE "LabOrders" ADD COLUMN IF NOT EXISTS "ReviewedByUserId" uuid REFERENCES "Users" ("Id") ON DELETE RESTRICT""",
        """ALTER TABLE "ImagingRequests" ADD COLUMN IF NOT EXISTS "ReviewedAtUtc" timestamp with time zone""",
        """ALTER TABLE "ImagingRequests" ADD COLUMN IF NOT EXISTS "ReviewedByUserId" uuid REFERENCES "Users" ("Id") ON DELETE RESTRICT""",
        // One open encounter per appointment. An old database may already have two; that must not stop the
        // application from starting. The services check the rule as well, one request at a time.
        """
        DO $$
        BEGIN
            IF EXISTS (
                SELECT 1 FROM "ClinicalEncounters" WHERE "AppointmentId" IS NOT NULL AND NOT "IsClosed"
                GROUP BY "AppointmentId" HAVING count(*) > 1
            ) THEN
                RAISE WARNING 'Some appointments have more than one open encounter; UX_ClinicalEncounters_OpenAppointment was not created.';
            ELSE
                CREATE UNIQUE INDEX IF NOT EXISTS "UX_ClinicalEncounters_OpenAppointment" ON "ClinicalEncounters" ("AppointmentId")
                    WHERE "AppointmentId" IS NOT NULL AND NOT "IsClosed";
            END IF;
        END $$
        """
    ];

    public static readonly string[] HospitalSettings =
    [
        """
        CREATE TABLE IF NOT EXISTS "HospitalSettings" (
            "Key" character varying(50) NOT NULL,
            "Value" character varying(200),
            "UpdatedAtUtc" timestamp with time zone NOT NULL,
            "UpdatedByUserId" uuid NOT NULL,
            CONSTRAINT "PK_HospitalSettings" PRIMARY KEY ("Key"),
            CONSTRAINT "FK_HospitalSettings_UpdatedBy" FOREIGN KEY ("UpdatedByUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
        )
        """
    ];
}
