using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace HospitalMS.Data.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HospitalProfiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "ProfileId",
                table: "Payments",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ProfileId",
                table: "Invoices",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "HospitalProfiles",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    TradingName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    PhysicalAddress = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    PostalAddress = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Website = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    RegistrationNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    TaxNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    DocumentFooter = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    DateFormat = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    TimeFormat = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    LogoFile = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LogoContentType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HospitalProfiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HospitalProfiles_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_ProfileId",
                table: "Payments",
                column: "ProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_ProfileId",
                table: "Invoices",
                column: "ProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_HospitalProfiles_CreatedByUserId",
                table: "HospitalProfiles",
                column: "CreatedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_HospitalProfiles_ProfileId",
                table: "Invoices",
                column: "ProfileId",
                principalTable: "HospitalProfiles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_HospitalProfiles_ProfileId",
                table: "Payments",
                column: "ProfileId",
                principalTable: "HospitalProfiles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_HospitalProfiles_ProfileId",
                table: "Invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_Payments_HospitalProfiles_ProfileId",
                table: "Payments");

            migrationBuilder.DropTable(
                name: "HospitalProfiles");

            migrationBuilder.DropIndex(
                name: "IX_Payments_ProfileId",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_ProfileId",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "ProfileId",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ProfileId",
                table: "Invoices");
        }
    }
}
