using HospitalMS.Data.Extensions;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalMS.Data.Persistence.Migrations;

[Migration("20261228180000_AddDoctorSchedules")]
public partial class AddDoctorSchedules : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var sql in SchedulingSchema.DoctorSchedules) migrationBuilder.Sql(sql);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_Appointments_PatientId_ScheduledAtUtc", table: "Appointments");
        migrationBuilder.DropIndex(name: "IX_Appointments_DoctorUserId_ScheduledAtUtc", table: "Appointments");
        migrationBuilder.DropTable(name: "DoctorDateChanges");
        migrationBuilder.DropTable(name: "DoctorSchedulePeriods");
        migrationBuilder.DropTable(name: "DoctorSchedules");
    }
}
