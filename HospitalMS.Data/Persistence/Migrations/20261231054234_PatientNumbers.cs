using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalMS.Data.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PatientNumbers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "PatientNumbers");

            // Numbers like MRN-000123 that were typed in before are followed, not repeated. Others are skipped one by one.
            migrationBuilder.Sql("""
                SELECT setval('"PatientNumbers"', max(substring("MedicalRecordNumber" from 5)::bigint))
                FROM "Patients" WHERE "MedicalRecordNumber" ~* '^MRN-[0-9]{1,6}$' HAVING max(substring("MedicalRecordNumber" from 5)::bigint) > 0;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropSequence(
                name: "PatientNumbers");
        }
    }
}
