using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalMS.Data.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TariffsPerPeriod : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InsuranceProviderTariffs",
                columns: table => new
                {
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    TariffScheduleId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InsuranceProviderTariffs", x => new { x.ProviderId, x.TariffScheduleId });
                    table.ForeignKey(
                        name: "FK_InsuranceProviderTariffs_InsuranceProviders_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "InsuranceProviders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InsuranceProviderTariffs_TariffSchedules_TariffScheduleId",
                        column: x => x.TariffScheduleId,
                        principalTable: "TariffSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InsuranceProviderTariffs_TariffScheduleId",
                table: "InsuranceProviderTariffs",
                column: "TariffScheduleId");

            // The tariff an insurer had until now is its first one.
            migrationBuilder.Sql("""
                INSERT INTO "InsuranceProviderTariffs" ("ProviderId", "TariffScheduleId")
                SELECT "Id", "TariffScheduleId" FROM "InsuranceProviders" WHERE "TariffScheduleId" IS NOT NULL;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_InsuranceProviders_TariffSchedules_TariffScheduleId",
                table: "InsuranceProviders");

            migrationBuilder.DropIndex(
                name: "IX_InsuranceProviders_TariffScheduleId",
                table: "InsuranceProviders");

            migrationBuilder.DropColumn(
                name: "TariffScheduleId",
                table: "InsuranceProviders");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TariffScheduleId",
                table: "InsuranceProviders",
                type: "uuid",
                nullable: true);

            // There is room for one only: the latest.
            migrationBuilder.Sql("""
                UPDATE "InsuranceProviders" p SET "TariffScheduleId" = (
                    SELECT t."TariffScheduleId" FROM "InsuranceProviderTariffs" t JOIN "TariffSchedules" s ON s."Id" = t."TariffScheduleId"
                    WHERE t."ProviderId" = p."Id" ORDER BY s."EffectiveFrom" DESC LIMIT 1);
                """);

            migrationBuilder.DropTable(
                name: "InsuranceProviderTariffs");

            migrationBuilder.CreateIndex(
                name: "IX_InsuranceProviders_TariffScheduleId",
                table: "InsuranceProviders",
                column: "TariffScheduleId");

            migrationBuilder.AddForeignKey(
                name: "FK_InsuranceProviders_TariffSchedules_TariffScheduleId",
                table: "InsuranceProviders",
                column: "TariffScheduleId",
                principalTable: "TariffSchedules",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
