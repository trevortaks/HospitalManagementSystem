using HospitalMS.Common.Text;
using HospitalMS.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HospitalMS.Tests.UnitTests;

public sealed class DatabaseErrorsTests
{
    private static DbUpdateException Failure(string sqlState, string message = "error",
        string? constraint = null, string? table = null, string? column = null) =>
        new("save failed", new PostgresException(message, "ERROR", "ERROR", sqlState,
            constraintName: constraint, tableName: table, columnName: column));

    [Fact]
    public void UniqueViolation_OnKnownIndex_UsesItsMessage()
    {
        var translated = DatabaseErrors.Translate(Failure(PostgresErrorCodes.UniqueViolation,
            constraint: "IX_Patients_MedicalRecordNumber", table: "Patients"));

        var duplicate = Assert.IsType<DuplicateRecordException>(translated);
        Assert.IsAssignableFrom<InvalidOperationException>(duplicate);
        Assert.Equal("A patient with this medical record number already exists.", duplicate.Message);
    }

    [Fact]
    public void UniqueViolation_OnUnknownIndex_DescribesTableAndColumns()
    {
        var translated = DatabaseErrors.Translate(Failure(PostgresErrorCodes.UniqueViolation,
            constraint: "IX_Widgets_SiteId_SerialCode", table: "Widgets"));

        Assert.Equal("A widget with the same site and serial code already exists.", translated!.Message);
    }

    [Fact]
    public void ForeignKeyViolation_OnDelete_SaysRecordIsInUse()
    {
        var translated = DatabaseErrors.Translate(Failure(PostgresErrorCodes.ForeignKeyViolation,
            "update or delete on table \"Patients\" violates foreign key constraint", table: "Patients"));

        var related = Assert.IsType<RelatedRecordException>(translated);
        Assert.Contains("patient can't be removed", related.Message);
    }

    [Fact]
    public void ForeignKeyViolation_OnInsert_SaysRelatedRecordIsMissing()
    {
        var translated = DatabaseErrors.Translate(Failure(PostgresErrorCodes.ForeignKeyViolation,
            "insert or update on table \"Appointments\" violates foreign key constraint", table: "Appointments"));

        Assert.IsType<RelatedRecordException>(translated);
        Assert.Contains("doesn't exist", translated!.Message);
    }

    [Fact]
    public void NotNullViolation_NamesTheColumn()
    {
        var translated = DatabaseErrors.Translate(Failure(PostgresErrorCodes.NotNullViolation, column: "Email"));

        Assert.IsType<InvalidFieldValueException>(translated);
        Assert.Equal("Email is required.", translated!.Message);
    }

    [Fact]
    public void OtherErrors_AreNotTranslated()
    {
        Assert.Null(DatabaseErrors.Translate(Failure(PostgresErrorCodes.DeadlockDetected)));
        Assert.Null(DatabaseErrors.Translate(new DbUpdateException("no inner")));
    }

    [Fact]
    public void ConcurrencyConflict_BecomesConcurrentUpdateException()
    {
        var translated = DatabaseErrors.Translate(new DbUpdateConcurrencyException("stale"));

        Assert.IsType<ConcurrentUpdateException>(translated);
        Assert.IsAssignableFrom<InvalidOperationException>(translated);
    }

    [Theory]
    [InlineData("MedicalRecordNumber", "Medical record number")]
    [InlineData("DateOfBirth", "Date of birth")]
    [InlineData("Email", "Email")]
    [InlineData("ICDCode", "Icd code")]
    public void Humanize_SplitsWords(string name, string expected)
    {
        Assert.Equal(expected, NameFormatting.Humanize(name));
    }
}
