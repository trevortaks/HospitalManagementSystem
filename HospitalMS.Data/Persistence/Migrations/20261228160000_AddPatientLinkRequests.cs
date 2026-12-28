using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalMS.Data.Persistence.Migrations;

[Migration("20261228160000_AddPatientLinkRequests")]
public partial class AddPatientLinkRequests : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PatientLinkRequests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                FirstName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                LastName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                DateOfBirth = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                PhoneNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                MedicalRecordNumber = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Pending"),
                RequestedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: true),
                ReviewedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                ReviewedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                ReviewNotes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PatientLinkRequests", x => x.Id);
                table.ForeignKey("FK_PatientLinkRequests_User", x => x.UserId, "Users", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_PatientLinkRequests_Patient", x => x.PatientId, "Patients", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_PatientLinkRequests_ReviewedBy", x => x.ReviewedByUserId, "Users", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "UX_PatientLinkRequests_UserId_Pending",
            table: "PatientLinkRequests",
            column: "UserId",
            unique: true,
            filter: "\"Status\" = 'Pending'");
        migrationBuilder.CreateIndex(name: "IX_PatientLinkRequests_Status", table: "PatientLinkRequests", column: "Status");
        migrationBuilder.CreateIndex(
            name: "UX_Users_LinkedPatientId",
            table: "Users",
            column: "LinkedPatientId",
            unique: true,
            filter: "\"LinkedPatientId\" IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "UX_Users_LinkedPatientId", table: "Users");
        migrationBuilder.DropTable(name: "PatientLinkRequests");
    }
}
