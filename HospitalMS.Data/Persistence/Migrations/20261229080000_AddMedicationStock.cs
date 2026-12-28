using HospitalMS.Data.Extensions;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalMS.Data.Persistence.Migrations;

[Migration("20261229080000_AddMedicationStock")]
public partial class AddMedicationStock : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var sql in PharmacySchema.MedicationStock) migrationBuilder.Sql(sql);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "StockShortages");
        migrationBuilder.DropColumn(name: "BatchId", table: "StockTransactions");
        migrationBuilder.DropTable(name: "StockBatches");
        migrationBuilder.DropColumn(name: "InventoryItemId", table: "Medications");
    }
}
