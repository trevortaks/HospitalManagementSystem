using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalMS.Data.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NewestFirstIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Prescriptions_PrescribedAtUtc",
                table: "Prescriptions",
                column: "PrescribedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_LabOrders_OrderedAtUtc",
                table: "LabOrders",
                column: "OrderedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_CreatedAtUtc",
                table: "Invoices",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_ImagingRequests_RequestedAtUtc",
                table: "ImagingRequests",
                column: "RequestedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_ClinicalEncounters_StartedAtUtc",
                table: "ClinicalEncounters",
                column: "StartedAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Prescriptions_PrescribedAtUtc",
                table: "Prescriptions");

            migrationBuilder.DropIndex(
                name: "IX_LabOrders_OrderedAtUtc",
                table: "LabOrders");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_CreatedAtUtc",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_ImagingRequests_RequestedAtUtc",
                table: "ImagingRequests");

            migrationBuilder.DropIndex(
                name: "IX_ClinicalEncounters_StartedAtUtc",
                table: "ClinicalEncounters");
        }
    }
}
