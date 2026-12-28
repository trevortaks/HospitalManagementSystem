using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalMS.Data.Persistence.Migrations;

/// <summary>
/// The indexes EF Core expects on foreign keys, which the hand-written tables did not have. "IF NOT EXISTS", because an old
/// installation may already have one of them.
/// </summary>
public partial class AddForeignKeyIndexes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var (table, column) in Columns)
            migrationBuilder.Sql($"CREATE INDEX IF NOT EXISTS \"IX_{table}_{column}\" ON \"{table}\" (\"{column}\")");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var (table, column) in Columns) migrationBuilder.DropIndex($"IX_{table}_{column}", table);
    }

    private static readonly (string Table, string Column)[] Columns =
    [
        ("VitalSigns", "RecordedByUserId"),
        ("VisitCharges", "CreatedByUserId"),
        ("VisitCharges", "EncounterId"),
        ("VisitCharges", "PatientId"),
        ("StockTransactions", "PerformedByUserId"),
        ("StockShortages", "CreatedByUserId"),
        ("StockShortages", "ResolvedByUserId"),
        ("QualityIncidents", "AssignedToUserId"),
        ("QualityIncidents", "PatientId"),
        ("QualityIncidents", "ReportedByUserId"),
        ("PurchaseOrders", "OrderedByUserId"),
        ("PurchaseOrderLines", "InventoryItemId"),
        ("Prescriptions", "DispensedByUserId"),
        ("Prescriptions", "MedicationId"),
        ("Prescriptions", "PrescribedByUserId"),
        ("Payments", "RecordedByUserId"),
        ("PatientLinkRequests", "PatientId"),
        ("PatientLinkRequests", "ReviewedByUserId"),
        ("PatientInsurances", "ProviderId"),
        ("PatientFeedback", "AppointmentId"),
        ("MedicationSchedules", "CreatedByUserId"),
        ("MedicationDoses", "RecordedByUserId"),
        ("MedicationDoses", "VoidedByUserId"),
        ("MaintenanceRequests", "AssignedToUserId"),
        ("MaintenanceRequests", "EquipmentId"),
        ("MaintenanceRequests", "RequestedByUserId"),
        ("MaintenanceRequests", "RoomId"),
        ("LeaveRequests", "ReviewedByUserId"),
        ("LabResults", "RecordedByUserId"),
        ("LabOrders", "OrderedByUserId"),
        ("LabOrders", "PanelId"),
        ("LabOrders", "ReviewedByUserId"),
        ("Invoices", "CreatedByUserId"),
        ("Invoices", "EncounterId"),
        ("InvoiceLineItems", "ChargeItemId"),
        ("InsuranceClaims", "PatientInsuranceId"),
        ("ImagingRequests", "RequestedByUserId"),
        ("ImagingRequests", "ReviewedByUserId"),
        ("ImagingReports", "RadiologyUserId"),
        ("HospitalSettings", "UpdatedByUserId"),
        ("GoodsReceipts", "ReceivedByUserId"),
        ("GoodsReceiptLines", "PurchaseOrderLineId"),
        ("DoctorDateChanges", "CreatedByUserId"),
        ("Departments", "HeadUserId"),
        ("ClinicalEncounters", "AttendingDoctorId"),
        ("BedAllocations", "AdmittedByUserId"),
        ("BedAllocations", "DischargedByUserId"),
        ("BedAllocations", "TransferredToBedId"),
        ("AutomaticPrices", "ChargeItemId"),
        ("AppointmentVitals", "RecordedByUserId"),
        ("AppointmentStatusChanges", "ChangedByUserId"),
        ("Admissions", "AdmittedByUserId"),
        ("Admissions", "ApprovedByUserId"),
        ("Admissions", "LeftRecordedByUserId"),
        ("AdmissionNotes", "CreatedByUserId"),
    ];
}
