using HospitalMS.Data.Extensions;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalMS.Data.Persistence.Migrations;

[Migration("20261230080000_AddAdmissions")]
public partial class AddAdmissions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var sql in InpatientSchema.Admissions) migrationBuilder.Sql(sql);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "MedicationDoses");
        migrationBuilder.DropTable(name: "MedicationSchedules");
        migrationBuilder.DropTable(name: "AdmissionNotes");
        migrationBuilder.DropTable(name: "Admissions");
        migrationBuilder.DropIndex(name: "IX_BedAllocations_EncounterId", table: "BedAllocations");
    }
}
