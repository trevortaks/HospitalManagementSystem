using HospitalMS.Common.Text;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HospitalMS.Data.Persistence;

/// <summary>A save broke a unique rule: another record already has this value.</summary>
public sealed class DuplicateRecordException(string message, Exception inner)
    : InvalidOperationException(message, inner);

/// <summary>
/// A save broke a foreign-key rule: the record is still referred to by others (on delete),
/// or it refers to a record that doesn't exist (on insert or update).
/// </summary>
public sealed class RelatedRecordException(string message, Exception inner)
    : InvalidOperationException(message, inner);

/// <summary>
/// The row was changed by another request between this request's read and its save
/// (a concurrency token no longer matched). Retrying against fresh data may succeed.
/// </summary>
public sealed class ConcurrentUpdateException(string message, Exception inner)
    : InvalidOperationException(message, inner);

/// <summary>A value the database refused: missing, too long, or outside its allowed range.</summary>
public sealed class InvalidFieldValueException(string message, Exception inner)
    : ArgumentException(message, inner);

/// <summary>
/// Turns PostgreSQL constraint violations into the exceptions services use for rule
/// violations, with a message fit to show a user, so they become a form error or a 4xx
/// instead of a 500. The database stays the last line of defence: two requests can both
/// pass a service's "is this free?" check, and only the constraint sees the second one.
/// </summary>
public static class DatabaseErrors
{
    private static readonly Dictionary<string, string> UniqueMessages = new(StringComparer.Ordinal)
    {
        ["IX_Patients_MedicalRecordNumber"] = "A patient with this medical record number already exists.",
        ["IX_Users_Username"] = "This username is already taken.",
        ["IX_LabOrderPanels_Code"] = "A lab panel with this code already exists.",
        ["IX_ImagingReports_RequestId"] = "This imaging request already has a report.",
        ["IX_ChargeItems_Code"] = "A charge item with this code already exists.",
        ["IX_Invoices_InvoiceNumber"] = "An invoice with this number already exists. Please try again.",
        ["IX_InsuranceClaims_ClaimNumber"] = "A claim with this claim number already exists.",
        ["IX_Beds_WardId_BedNumber"] = "This ward already has a bed with this number.",
        ["IX_BedAllocations_BedId_Active"] = "This bed is already occupied.",
        ["IX_InventoryCategories_Name"] = "An inventory category with this name already exists.",
        ["IX_InventoryItems_Code"] = "An inventory item with this code already exists.",
        ["IX_PurchaseOrders_OrderNumber"] = "A purchase order with this number already exists. Please try again.",
        ["IX_Rooms_RoomNumber"] = "A room with this number already exists.",
        ["IX_Equipment_Code"] = "Equipment with this code already exists.",
        ["IX_Departments_Name"] = "A department with this name already exists.",
        ["IX_EmployeeRecords_EmployeeNumber"] = "An employee with this employee number already exists.",
        ["IX_EmployeeRecords_UserId"] = "This user already has an employee record.",
        ["IX_AppointmentVitals_AppointmentId"] = "Vitals have already been recorded for this appointment."
    };

    /// <summary>Returns the user-facing exception for a constraint violation, or null for anything else.</summary>
    public static Exception? Translate(DbUpdateException exception)
    {
        if (exception is DbUpdateConcurrencyException)
            return new ConcurrentUpdateException(
                "This record was changed by someone else at the same time. Reload it and try again.", exception);

        if (exception.InnerException is not PostgresException pg)
            return null;

        return pg.SqlState switch
        {
            PostgresErrorCodes.UniqueViolation => new DuplicateRecordException(
                pg.ConstraintName is { } name && UniqueMessages.TryGetValue(name, out var message)
                    ? message
                    : $"A {Describe(pg.TableName, "record")} with the same {DescribeIndexColumns(pg.ConstraintName)} already exists.",
                exception),

            // "update or delete on table X violates foreign key ..." means X is still referenced.
            PostgresErrorCodes.ForeignKeyViolation when pg.MessageText.StartsWith("update or delete", StringComparison.Ordinal)
                => new RelatedRecordException(
                    $"This {Describe(pg.TableName, "record")} can't be removed because other records refer to it.",
                    exception),
            PostgresErrorCodes.ForeignKeyViolation => new RelatedRecordException(
                "A selected related record doesn't exist. Refresh the page and try again.", exception),

            PostgresErrorCodes.NotNullViolation => new InvalidFieldValueException(
                $"{NameFormatting.Humanize(pg.ColumnName ?? "A field")} is required.", exception),
            PostgresErrorCodes.StringDataRightTruncation => new InvalidFieldValueException(
                "One of the values is longer than allowed.", exception),
            PostgresErrorCodes.CheckViolation => new InvalidFieldValueException(
                "One of the values is outside the allowed range.", exception),
            _ => null
        };
    }

    /// <summary>"InventoryItems" → "inventory item".</summary>
    private static string Describe(string? table, string fallback)
    {
        if (string.IsNullOrWhiteSpace(table)) return fallback;
        var singular = table.EndsWith("ies", StringComparison.Ordinal) ? table[..^3] + "y"
            : table.EndsWith("s", StringComparison.Ordinal) ? table[..^1]
            : table;
        return NameFormatting.Humanize(singular).ToLowerInvariant();
    }

    /// <summary>"IX_Rooms_Building_RoomNumber" → "building and room number".</summary>
    private static string DescribeIndexColumns(string? indexName)
    {
        var parts = indexName?.Split('_') ?? [];
        return parts.Length > 2
            ? string.Join(" and ", parts.Skip(2).Select(p => NameFormatting.Humanize(p.EndsWith("Id", StringComparison.Ordinal) ? p[..^2] : p).ToLowerInvariant()))
            : "values";
    }
}
