using HospitalMS.Data.Extensions;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalMS.Data.Persistence.Migrations;

[Migration("20261229100000_AddVisitCharges")]
public partial class AddVisitCharges : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var sql in BillingSchema.VisitCharges) migrationBuilder.Sql(sql);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "VisitCharges");
        migrationBuilder.DropTable(name: "AutomaticPrices");
    }
}
