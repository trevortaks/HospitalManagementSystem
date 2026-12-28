namespace HospitalMS.Data.Extensions;

/// <summary>
/// Rules that the data of an old installation may still break. They run at every start and not once as a migration, so
/// that the index is created at the first start after someone has corrected the data.
/// </summary>
internal static class LateIndexes
{
    public static readonly string[] All =
    [
        // One account per patient.
        """
        DO $$
        BEGIN
            IF EXISTS (
                SELECT 1 FROM "Users" WHERE "LinkedPatientId" IS NOT NULL
                GROUP BY "LinkedPatientId" HAVING count(*) > 1
            ) THEN
                RAISE WARNING 'Some patients are linked to more than one account; UX_Users_LinkedPatientId was not created.';
            ELSE
                CREATE UNIQUE INDEX IF NOT EXISTS "UX_Users_LinkedPatientId" ON "Users" ("LinkedPatientId") WHERE "LinkedPatientId" IS NOT NULL;
            END IF;
        END $$
        """,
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
}
