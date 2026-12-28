using HospitalMS.Data.Extensions;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalMS.Data.Persistence.Migrations;

/// <summary>
/// All tables up to Phase 7. Works on an empty database and on every older installation, where it adds what is missing and
/// changes nothing else. The snapshot beside it was compared with the tables that the script creates.
/// </summary>
public partial class Baseline : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var sql in BaselineSchema.Baseline) migrationBuilder.Sql(sql);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("The baseline cannot be undone: that would delete all data.");
}
