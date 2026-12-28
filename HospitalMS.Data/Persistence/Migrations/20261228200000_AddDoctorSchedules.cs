using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalMS.Data.Persistence.Migrations;

[Migration("20261228200000_AddDoctorSchedules")]
public partial class AddDoctorSchedules : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "DoctorWorkingHours",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DoctorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                DayOfWeek = table.Column<int>(type: "integer", nullable: false),
                StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DoctorWorkingHours", x => x.Id);
                table.ForeignKey("FK_DoctorWorkingHours_Doctor", x => x.DoctorUserId, "Users", "Id", onDelete: ReferentialAction.Cascade);
            });
        migrationBuilder.CreateIndex(name: "IX_DoctorWorkingHours_DoctorUserId", table: "DoctorWorkingHours", column: "DoctorUserId");

        migrationBuilder.CreateTable(
            name: "DoctorTimeOff",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DoctorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                StartsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                EndsAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DoctorTimeOff", x => x.Id);
                table.ForeignKey("FK_DoctorTimeOff_Doctor", x => x.DoctorUserId, "Users", "Id", onDelete: ReferentialAction.Cascade);
                table.ForeignKey("FK_DoctorTimeOff_CreatedBy", x => x.CreatedByUserId, "Users", "Id", onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex(
            name: "IX_DoctorTimeOff_DoctorUserId_EndsAtUtc", table: "DoctorTimeOff", columns: ["DoctorUserId", "EndsAtUtc"]);

        migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS btree_gist;");
        migrationBuilder.Sql("""
            ALTER TABLE "Appointments" ADD CONSTRAINT "EX_Appointments_DoctorTime" EXCLUDE USING gist (
                "DoctorUserId" WITH =,
                tsrange("ScheduledAtUtc" AT TIME ZONE 'UTC', ("ScheduledAtUtc" AT TIME ZONE 'UTC') + greatest("DurationMinutes", 0) * interval '1 minute') WITH &&
            ) WHERE ("Status" NOT IN ('Completed', 'Cancelled', 'NoShow'));
            """);
        migrationBuilder.Sql("""
            ALTER TABLE "Appointments" ADD CONSTRAINT "EX_Appointments_PatientTime" EXCLUDE USING gist (
                "PatientId" WITH =,
                tsrange("ScheduledAtUtc" AT TIME ZONE 'UTC', ("ScheduledAtUtc" AT TIME ZONE 'UTC') + greatest("DurationMinutes", 0) * interval '1 minute') WITH &&
            ) WHERE ("Status" NOT IN ('Completed', 'Cancelled', 'NoShow'));
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "Appointments" DROP CONSTRAINT IF EXISTS "EX_Appointments_PatientTime";
            ALTER TABLE "Appointments" DROP CONSTRAINT IF EXISTS "EX_Appointments_DoctorTime";
            """);
        migrationBuilder.DropTable(name: "DoctorTimeOff");
        migrationBuilder.DropTable(name: "DoctorWorkingHours");
    }
}
