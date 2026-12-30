using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalMS.Data.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Tariffs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Plan",
                table: "PatientInsurances",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TariffScheduleId",
                table: "InsuranceProviders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Plan",
                table: "InsuranceClaims",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TariffName",
                table: "InsuranceClaims",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TariffCode",
                table: "ChargeItems",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TariffName",
                table: "ChargeItems",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TariffSection",
                table: "ChargeItems",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "InsuranceClaimLine",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClaimId = table.Column<Guid>(type: "uuid", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    TariffCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    Charged = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Tariff = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    Note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InsuranceClaimLine", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InsuranceClaimLine_InsuranceClaims_ClaimId",
                        column: x => x.ClaimId,
                        principalTable: "InsuranceClaims",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TariffSchedules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ExchangeRate = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    ExchangeRateSetAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Plans = table.Column<string[]>(type: "text[]", nullable: false),
                    LastImport = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TariffSchedules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TariffItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ScheduleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Section = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Continues = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Category = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    Note = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    PlanAmounts = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TariffItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TariffItems_TariffSchedules_ScheduleId",
                        column: x => x.ScheduleId,
                        principalTable: "TariffSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InsuranceProviders_TariffScheduleId",
                table: "InsuranceProviders",
                column: "TariffScheduleId");

            migrationBuilder.CreateIndex(
                name: "IX_InsuranceClaimLine_ClaimId_Position",
                table: "InsuranceClaimLine",
                columns: new[] { "ClaimId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TariffItems_ScheduleId_Section_Code",
                table: "TariffItems",
                columns: new[] { "ScheduleId", "Section", "Code" });

            migrationBuilder.CreateIndex(
                name: "IX_TariffSchedules_Name",
                table: "TariffSchedules",
                column: "Name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_InsuranceProviders_TariffSchedules_TariffScheduleId",
                table: "InsuranceProviders",
                column: "TariffScheduleId",
                principalTable: "TariffSchedules",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_InsuranceProviders_TariffSchedules_TariffScheduleId",
                table: "InsuranceProviders");

            migrationBuilder.DropTable(
                name: "InsuranceClaimLine");

            migrationBuilder.DropTable(
                name: "TariffItems");

            migrationBuilder.DropTable(
                name: "TariffSchedules");

            migrationBuilder.DropIndex(
                name: "IX_InsuranceProviders_TariffScheduleId",
                table: "InsuranceProviders");

            migrationBuilder.DropColumn(
                name: "Plan",
                table: "PatientInsurances");

            migrationBuilder.DropColumn(
                name: "TariffScheduleId",
                table: "InsuranceProviders");

            migrationBuilder.DropColumn(
                name: "Plan",
                table: "InsuranceClaims");

            migrationBuilder.DropColumn(
                name: "TariffName",
                table: "InsuranceClaims");

            migrationBuilder.DropColumn(
                name: "TariffCode",
                table: "ChargeItems");

            migrationBuilder.DropColumn(
                name: "TariffName",
                table: "ChargeItems");

            migrationBuilder.DropColumn(
                name: "TariffSection",
                table: "ChargeItems");
        }
    }
}
