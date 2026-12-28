using HospitalMS.Data.Extensions;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalMS.Data.Persistence.Migrations;

[Migration("20261228220000_AddHospitalSettings")]
public partial class AddHospitalSettings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var sql in SchedulingSchema.HospitalSettings) migrationBuilder.Sql(sql);
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(name: "HospitalSettings");
}
