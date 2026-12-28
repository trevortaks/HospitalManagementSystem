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
}
