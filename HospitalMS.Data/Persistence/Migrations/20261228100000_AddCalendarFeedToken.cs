using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalMS.Data.Persistence.Migrations;

[Migration("20261228100000_AddCalendarFeedToken")]
public partial class AddCalendarFeedToken : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CalendarFeedTokenHash",
            table: "Users",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Users_CalendarFeedTokenHash",
            table: "Users",
            column: "CalendarFeedTokenHash",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_Users_CalendarFeedTokenHash", table: "Users");
        migrationBuilder.DropColumn(name: "CalendarFeedTokenHash", table: "Users");
    }
}
