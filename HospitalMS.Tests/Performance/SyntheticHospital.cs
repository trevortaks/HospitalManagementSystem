using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Npgsql;

namespace HospitalMS.Tests.Performance;

/// <param name="History">What one patient who comes often has: this many visits, and prescriptions, tests and invoices to match.</param>
/// <param name="Visits">Past visits of everyone else, shared by the doctors.</param>
/// <param name="Catalogue">Medications, stock items, suppliers and other things that are listed.</param>
public sealed record HospitalSize(int Patients, int Staff, int Visits, int History, int Catalogue)
{
    public static readonly HospitalSize Large = new(20_000, 400, 60_000, 300, 2_000);
}

/// <summary>
/// An invented hospital of any size. The same size gives the same records, except that their dates count back from today.
/// Names are numbers: nothing comes from real people.
/// </summary>
public sealed class SyntheticHospital(HospitalSize size)
{
    public const string Password = "a-long-password";
    private readonly Random _random = new(2026);
    private readonly DateTime _now = DateTime.UtcNow;
    private readonly List<object> _rows = [];

    public User Admin { get; private set; } = null!;
    public User Doctor { get; private set; } = null!;
    public User Accounts { get; private set; } = null!;
    public User Pharmacist { get; private set; } = null!;
    public Patient Regular { get; private set; } = null!;

    private Guid NewId()
    {
        var bytes = new byte[16];
        _random.NextBytes(bytes);
        return new Guid(bytes);
    }

    private T Add<T>(T row) where T : class
    {
        _rows.Add(row);
        return row;
    }

    private T Any<T>(IReadOnlyList<T> of) => of[_random.Next(of.Count)];

    public async Task LoadAsync(HospitalDbContext context)
    {
        var hash = new PasswordHasher().HashPassword(Password);
        User Staff(string name, string role) => Add(new User
        {
            Id = NewId(), Username = name, FirstName = role, LastName = name, Email = $"{name}@staff.test", Role = role, PasswordHash = hash, CreatedAtUtc = _now.AddDays(-900)
        });
        (Admin, Doctor) = (Staff("admin", UserRoles.Admin), Staff("doctor", UserRoles.Doctor));
        (Accounts, Pharmacist) = (Staff("accounts", UserRoles.AccountsManager), Staff("pharmacist", UserRoles.Pharmacist));
        List<User> staff = [Admin, Doctor, Accounts, Pharmacist];
        for (var i = staff.Count; i < size.Staff; i++) staff.Add(Staff($"staff{i:0000}", i % 3 == 0 ? UserRoles.Doctor : UserRoles.Nurse));
        var doctors = staff.Where(u => u.Role == UserRoles.Doctor).ToList();

        var departments = Enumerable.Range(1, 12).Select(i => Add(new Department { Id = NewId(), Name = $"Department {i}" })).ToList();
        for (var i = 0; i < staff.Count; i++)
        {
            var employee = Add(new EmployeeRecord
            {
                Id = NewId(), UserId = staff[i].Id, DepartmentId = Any(departments).Id, EmployeeNumber = $"E{i:00000}", JobTitle = staff[i].Role, HiredAtUtc = _now.Date.AddDays(-800)
            });
            for (var l = 0; l < 4; l++)
                Add(new LeaveRequest
                {
                    Id = NewId(), EmployeeRecordId = employee.Id, StartDate = _now.Date.AddDays(-90 * l - 30), EndDate = _now.Date.AddDays(-90 * l - 25),
                    Status = LeaveRequestStatus.Approved, RequestedAtUtc = _now.AddDays(-90 * l - 60)
                });
        }

        var category = Add(new InventoryCategory { Id = NewId(), Name = "Medicines" });
        var medications = new List<Medication>();
        for (var i = 0; i < size.Catalogue; i++)
        {
            var item = Add(new InventoryItem
            {
                Id = NewId(), CategoryId = category.Id, Code = $"I{i:00000}", Name = $"Item {i:00000}", ReorderLevel = 20, CurrentStock = _random.Next(10, 500), UnitCost = 2
            });
            medications.Add(Add(new Medication { Id = NewId(), GenericName = $"Medicine {i:00000}", Form = "Tablet", Strength = "5 mg", InventoryItemId = item.Id }));
            Add(new Supplier { Id = NewId(), Name = $"Supplier {i:00000}" });
            var equipment = Add(new Equipment { Id = NewId(), Code = $"Q{i:00000}", Name = $"Equipment {i:00000}", EquipmentType = "Monitor" });
            Add(new MaintenanceRequest
            {
                Id = NewId(), Title = $"Repair {i}", Description = "Checked", EquipmentId = equipment.Id, RequestedByUserId = Admin.Id, Status = i % 10 == 0 ? "Open" : "Closed", RequestedAtUtc = _now.AddHours(-i)
            });
            Add(new QualityIncident
            {
                Id = NewId(), Title = $"Incident {i}", Description = "Looked into", ReportedByUserId = Admin.Id, Status = i % 10 == 0 ? "Open" : "Closed", OccurredAtUtc = _now.AddHours(-i), ReportedAtUtc = _now.AddHours(-i)
            });
        }
        var services = Enumerable.Range(1, 40).Select(i => Add(new ChargeItem { Id = NewId(), Code = $"S{i:000}", Description = $"Service {i}", UnitPrice = i })).ToList();
        var panels = Enumerable.Range(1, 20).Select(i => Add(new LabOrderPanel { Id = NewId(), Code = $"P{i:00}", Name = $"Panel {i}" })).ToList();

        var patients = Enumerable.Range(0, size.Patients).Select(i => Add(new Patient
        {
            Id = NewId(), MedicalRecordNumber = $"MRN-{i:000000}", FirstName = $"First{i}", LastName = $"Last{i % 500:000}", DateOfBirth = new DateTime(1930 + i % 90, 1 + i % 12, 1),
            Gender = i % 2 == 0 ? "Female" : "Male", CreatedAtUtc = _now.AddMinutes(-30 * i)
        })).ToList();
        Regular = patients[size.Patients / 2];
        for (var i = 0; i < size.Patients / 10; i++) Add(new PatientFeedback { Id = NewId(), PatientId = patients[i].Id, OverallRating = 1 + i % 5, SubmittedAtUtc = _now.AddHours(-i) });

        for (var i = 0; i < size.Visits + size.History; i++)
        {
            var (patient, doctor) = (i < size.History ? Regular : Any(patients), i % 10 == 0 ? Doctor : Any(doctors));
            var at = _now.AddMinutes(-20 * (i < size.History ? i * 200 : i));
            var visit = Add(new Appointment
            {
                Id = NewId(), PatientId = patient.Id, DoctorUserId = doctor.Id, ScheduledAtUtc = at, DurationMinutes = 15, Status = AppointmentStatus.Completed, Type = AppointmentType.General, CreatedAtUtc = at
            });
            Add(new Notification { Id = NewId(), UserId = Doctor.Id, Kind = NotificationKind.AppointmentBooked, SubjectId = visit.Id, AboutUtc = at, EventKey = $"{visit.Id}", CreatedAtUtc = at });
            Add(new OutboxMessage
            {
                Id = NewId(), Channel = MessageChannel.Email, Kind = NotificationKind.AppointmentBooked, PatientId = patient.Id, SubjectId = visit.Id, AboutUtc = at, EventKey = $"{visit.Id}",
                Status = i % 50 == 0 ? OutboxStatus.Failed : OutboxStatus.Sent, Attempts = 1, CreatedAtUtc = at, NextAttemptAtUtc = at, ExpiresAtUtc = at, FinishedAtUtc = at
            });
            var encounter = Add(new ClinicalEncounter
            {
                Id = NewId(), PatientId = patient.Id, AppointmentId = visit.Id, AttendingDoctorId = doctor.Id, EncounterType = EncounterType.Outpatient, StartedAtUtc = at, CreatedAtUtc = at,
                IsClosed = i % 200 != 0, ChiefComplaint = "Headache since yesterday", Assessment = new string('a', 200)
            });
            for (var n = 0; n < 2; n++)
            {
                Add(new VitalSigns { Id = NewId(), EncounterId = encounter.Id, RecordedByUserId = doctor.Id, RecordedAtUtc = at, HeartRateBpm = 70 });
                Add(new Diagnosis { Id = NewId(), EncounterId = encounter.Id, IcdCode = "R51", Description = "Headache", CreatedAtUtc = at });
            }
            Add(new Prescription
            {
                Id = NewId(), EncounterId = encounter.Id, PatientId = patient.Id, PrescribedByUserId = doctor.Id, MedicationId = Any(medications).Id, Dose = "5 mg", Frequency = "Daily", DurationDays = 7,
                Status = PrescriptionStatus.Dispensed, PrescribedAtUtc = at
            });
            if (i % 2 == 0)
            {
                var order = Add(new LabOrder
                {
                    Id = NewId(), EncounterId = encounter.Id, PatientId = patient.Id, OrderedByUserId = doctor.Id, PanelId = Any(panels).Id, Priority = "Routine", Status = LabOrderStatus.Resulted, OrderedAtUtc = at
                });
                for (var n = 0; n < 3; n++)
                    Add(new LabResult { Id = NewId(), OrderId = order.Id, RecordedByUserId = doctor.Id, AnalyteName = $"Analyte {n}", Value = "1", Flag = "Normal", RecordedAtUtc = at });
            }
            if (i % 4 == 0)
                Add(new ImagingRequest
                {
                    Id = NewId(), EncounterId = encounter.Id, PatientId = patient.Id, RequestedByUserId = doctor.Id, Modality = "XRay", BodyPart = "Chest", Priority = "Routine", Status = ImagingRequestStatus.Requested, RequestedAtUtc = at
                });
            AddInvoice(i, patient, encounter, at, services);
        }

        await CopyAsync(context);
    }

    private void AddInvoice(int number, Patient patient, ClinicalEncounter encounter, DateTime at, IReadOnlyList<ChargeItem> services)
    {
        var lines = Enumerable.Range(0, 3).Select(_ => Any(services)).ToList();
        var total = lines.Sum(s => s.UnitPrice);
        var paid = number % 5 == 0 ? 0 : number % 5 == 1 ? 1 : total;
        var invoice = Add(new Invoice
        {
            Id = NewId(), InvoiceNumber = $"INV-{number:0000000}", PatientId = patient.Id, EncounterId = encounter.Id, CreatedByUserId = Accounts.Id, SubtotalAmount = total, TotalAmount = total, PaidAmount = paid,
            Status = paid == 0 ? InvoiceStatus.Issued : paid < total ? InvoiceStatus.PartiallyPaid : InvoiceStatus.Paid, IssuedAtUtc = at, CreatedAtUtc = at, UpdatedAtUtc = at
        });
        foreach (var service in lines)
            Add(new InvoiceLineItem { Id = NewId(), InvoiceId = invoice.Id, ChargeItemId = service.Id, Description = service.Description, UnitPrice = service.UnitPrice, TotalPrice = service.UnitPrice });
        if (paid > 0) Add(new Payment { Id = NewId(), InvoiceId = invoice.Id, RecordedByUserId = Accounts.Id, Amount = paid, Method = number % 2 == 0 ? PaymentMethod.Cash : PaymentMethod.Card, PaidAtUtc = at });
    }

    /// <summary>Sends the rows with COPY. The columns come from EF Core's model, so a new column needs no change here.</summary>
    private async Task CopyAsync(HospitalDbContext context)
    {
        await context.Database.OpenConnectionAsync();
        var connection = (NpgsqlConnection)context.Database.GetDbConnection();
        foreach (var group in _rows.GroupBy(r => r.GetType())) // in the order they were made, so what they refer to comes first
        {
            var type = context.Model.FindEntityType(group.Key)!;
            var columns = type.GetProperties().Where(p => p.GetColumnName() != "xmin" && !p.IsShadowProperty())
                .Select(p => (Name: p.GetColumnName(), Type: p.GetColumnType().Split('(')[0], Get: p.GetGetter(), p.GetTypeMapping().Converter)).ToList();
            await using var writer = await connection.BeginBinaryImportAsync(
                $"COPY \"{type.GetTableName()}\" ({string.Join(", ", columns.Select(c => $"\"{c.Name}\""))}) FROM STDIN (FORMAT BINARY)");
            foreach (var row in group)
            {
                await writer.StartRowAsync();
                foreach (var column in columns)
                {
                    var value = column.Get.GetClrValue(row);
                    if (column.Converter is { } converter) value = converter.ConvertToProvider(value);
                    if (value is null) await writer.WriteNullAsync();
                    else await writer.WriteAsync(value, column.Type);
                }
            }
            await writer.CompleteAsync();
        }
        _rows.Clear();
        await context.Database.ExecuteSqlRawAsync("ANALYZE");
    }
}
