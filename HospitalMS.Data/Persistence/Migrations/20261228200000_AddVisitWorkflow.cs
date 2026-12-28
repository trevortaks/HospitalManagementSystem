using HospitalMS.Data.Extensions;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalMS.Data.Persistence.Migrations;

[Migration("20261228200000_AddVisitWorkflow")]
public partial class AddVisitWorkflow : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var sql in SchedulingSchema.VisitWorkflow) migrationBuilder.Sql(sql);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""DROP INDEX IF EXISTS "UX_ClinicalEncounters_OpenAppointment" """);
        migrationBuilder.DropColumn(name: "ReviewedByUserId", table: "ImagingRequests");
        migrationBuilder.DropColumn(name: "ReviewedAtUtc", table: "ImagingRequests");
        migrationBuilder.DropColumn(name: "ReviewedByUserId", table: "LabOrders");
        migrationBuilder.DropColumn(name: "ReviewedAtUtc", table: "LabOrders");
        migrationBuilder.DropTable(name: "AppointmentStatusChanges");
        migrationBuilder.DropColumn(name: "IsWalkIn", table: "Appointments");
        migrationBuilder.DropColumn(name: "QueueNumber", table: "Appointments");
        migrationBuilder.DropColumn(name: "ArrivedAtUtc", table: "Appointments");
    }
}
