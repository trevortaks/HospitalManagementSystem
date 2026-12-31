using System.Text.Json;
using HospitalMS.Common.Audit;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HospitalMS.Data.Persistence;

public class HospitalDbContext(DbContextOptions<HospitalDbContext> options) : DbContext(options), IAuditTrailStore
{
    // Column sizes of AuditEntries; see the AuditEntry configuration in OnModelCreating.
    private const int AuditEntityTypeMaxLength = 100;
    private const int AuditDetailsMaxLength = 2000;
    private const int AuditUsernameMaxLength = 100;
    private const int AuditIpAddressMaxLength = 45;

    // Npgsql requires Kind=Utc for timestamp with time zone. These converters normalize any
    // DateTime (including Kind=Unspecified from JSON deserialization) to UTC before writing.
    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : DateTime.SpecifyKind(v, DateTimeKind.Utc),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    private sealed class NullableUtcDateTimeConverter() : ValueConverter<DateTime?, DateTime?>(
        v => v == null ? null : v.Value.Kind == DateTimeKind.Utc ? v : (DateTime?)DateTime.SpecifyKind(v.Value, DateTimeKind.Utc),
        v => v == null ? null : (DateTime?)DateTime.SpecifyKind(v.Value, DateTimeKind.Utc));

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>();
    }

    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<User> Users => Set<User>();
    public DbSet<AccountToken> AccountTokens => Set<AccountToken>();
    public DbSet<UserAuthenticator> UserAuthenticators => Set<UserAuthenticator>();
    public DbSet<WebSession> WebSessions => Set<WebSession>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<AppointmentVitals> AppointmentVitals => Set<AppointmentVitals>();
    public DbSet<ClinicalEncounter> ClinicalEncounters => Set<ClinicalEncounter>();
    public DbSet<Diagnosis> Diagnoses => Set<Diagnosis>();
    public DbSet<VitalSigns> VitalSigns => Set<VitalSigns>();
    public DbSet<Medication> Medications => Set<Medication>();
    public DbSet<Prescription> Prescriptions => Set<Prescription>();
    public DbSet<PatientPortalSession> PatientPortalSessions => Set<PatientPortalSession>();
    public DbSet<PatientLinkRequest> PatientLinkRequests => Set<PatientLinkRequest>();
    public DbSet<LabOrderPanel> LabOrderPanels => Set<LabOrderPanel>();
    public DbSet<LabOrder> LabOrders => Set<LabOrder>();
    public DbSet<LabResult> LabResults => Set<LabResult>();
    public DbSet<ImagingRequest> ImagingRequests => Set<ImagingRequest>();
    public DbSet<ImagingReport> ImagingReports => Set<ImagingReport>();
    public DbSet<ChargeItem> ChargeItems => Set<ChargeItem>();
    public DbSet<TariffSchedule> TariffSchedules => Set<TariffSchedule>();
    public DbSet<TariffItem> TariffItems => Set<TariffItem>();
    public DbSet<InsuranceProvider> InsuranceProviders => Set<InsuranceProvider>();
    public DbSet<InsuranceProviderTariff> InsuranceProviderTariffs => Set<InsuranceProviderTariff>();
    public DbSet<PatientInsurance> PatientInsurances => Set<PatientInsurance>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLineItem> InvoiceLineItems => Set<InvoiceLineItem>();
    public DbSet<AutomaticPrice> AutomaticPrices => Set<AutomaticPrice>();
    public DbSet<VisitCharge> VisitCharges => Set<VisitCharge>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Refund> Refunds => Set<Refund>();
    public DbSet<PaymentAdjustment> PaymentAdjustments => Set<PaymentAdjustment>();
    public DbSet<CreditNote> CreditNotes => Set<CreditNote>();
    public DbSet<CreditNoteLine> CreditNoteLines => Set<CreditNoteLine>();
    public DbSet<CashierShift> CashierShifts => Set<CashierShift>();
    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();
    public DbSet<InsuranceClaim> InsuranceClaims => Set<InsuranceClaim>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();
    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();
    public DbSet<GoodsReceiptLine> GoodsReceiptLines => Set<GoodsReceiptLine>();
    public DbSet<InventoryCategory> InventoryCategories => Set<InventoryCategory>();
    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();
    public DbSet<StockTransaction> StockTransactions => Set<StockTransaction>();
    public DbSet<StockBatch> StockBatches => Set<StockBatch>();
    public DbSet<StockShortage> StockShortages => Set<StockShortage>();
    public DbSet<Ward> Wards => Set<Ward>();
    public DbSet<Bed> Beds => Set<Bed>();
    public DbSet<BedAllocation> BedAllocations => Set<BedAllocation>();
    public DbSet<Admission> Admissions => Set<Admission>();
    public DbSet<AdmissionNote> AdmissionNotes => Set<AdmissionNote>();
    public DbSet<MedicationSchedule> MedicationSchedules => Set<MedicationSchedule>();
    public DbSet<MedicationDose> MedicationDoses => Set<MedicationDose>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Equipment> Equipment => Set<Equipment>();
    public DbSet<MaintenanceRequest> MaintenanceRequests => Set<MaintenanceRequest>();
    public DbSet<QualityIncident> QualityIncidents => Set<QualityIncident>();
    public DbSet<PatientFeedback> PatientFeedback => Set<PatientFeedback>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<EmployeeRecord> EmployeeRecords => Set<EmployeeRecord>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<AppointmentStatusChange> AppointmentStatusChanges => Set<AppointmentStatusChange>();
    public DbSet<DoctorSchedule> DoctorSchedules => Set<DoctorSchedule>();
    public DbSet<DoctorDateChange> DoctorDateChanges => Set<DoctorDateChange>();
    public DbSet<HospitalSetting> HospitalSettings => Set<HospitalSetting>();
    public DbSet<HospitalProfile> HospitalProfiles => Set<HospitalProfile>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationMute> NotificationMutes => Set<NotificationMute>();
    public DbSet<AppointmentReminder> AppointmentReminders => Set<AppointmentReminder>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<MessageTemplate> MessageTemplates => Set<MessageTemplate>();

    /// <summary>
    /// Called by <see cref="AuditInterceptor"/> while a save is starting: adds one AuditEntries row per
    /// changed entity, so the audit trail is written in the same save as the changes it records.
    /// </summary>
    public IReadOnlyList<object> AddAuditRecords(IReadOnlyList<AuditLog> records)
    {
        var entries = records.Select(static record => new AuditEntry
        {
            EntityType          = Truncate(record.Resource, AuditEntityTypeMaxLength)!,
            EntityId            = Guid.TryParse(record.EntityId, out var entityId) ? entityId : null,
            Action              = record.Action,
            Details             = Truncate(record.Details, AuditDetailsMaxLength),
            PerformedAtUtc      = record.Timestamp.UtcDateTime,
            PerformedByUserId   = Guid.TryParse(record.UserId, out var userId) ? userId : null,
            PerformedByUsername = Truncate(record.Username, AuditUsernameMaxLength),
            IpAddress           = Truncate(record.IpAddress, AuditIpAddressMaxLength)
        }).ToArray();

        AuditEntries.AddRange(entries);
        return entries;
    }

    private static string? Truncate(string? value, int maxLength) =>
        value is null || value.Length <= maxLength ? value : string.Concat(value.AsSpan(0, maxLength - 1), "…");

    /// <summary>Counts the numbers given to new patients.</summary>
    public const string PatientNumberSequence = "PatientNumbers";

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasSequence<long>(PatientNumberSequence);

        modelBuilder.Entity<Patient>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.MedicalRecordNumber).HasMaxLength(32).IsRequired();
            entity.Property(p => p.FirstName).HasMaxLength(100).IsRequired();
            entity.Property(p => p.LastName).HasMaxLength(100).IsRequired();
            entity.Property(p => p.Email).HasMaxLength(256);
            entity.Property(p => p.PhoneNumber).HasMaxLength(20);
            entity.Property(p => p.Gender).HasMaxLength(20);
            entity.Property(p => p.BloodGroup).HasMaxLength(5);
            entity.Property(p => p.AddressLine1).HasMaxLength(200);
            entity.Property(p => p.AddressLine2).HasMaxLength(200);
            entity.Property(p => p.City).HasMaxLength(100);
            entity.Property(p => p.State).HasMaxLength(100);
            entity.Property(p => p.PostalCode).HasMaxLength(20);
            entity.Property(p => p.Country).HasMaxLength(100);
            entity.Property(p => p.EmergencyContactName).HasMaxLength(200);
            entity.Property(p => p.EmergencyContactPhone).HasMaxLength(20);
            entity.Property(p => p.EmergencyContactRelationship).HasMaxLength(100);
            entity.Property(p => p.EmergencyContactEmail).HasMaxLength(256);
            entity.Property(p => p.Allergies).HasMaxLength(2000);
            entity.Property(p => p.ChronicConditions).HasMaxLength(2000);
            entity.Property(p => p.Notes).HasMaxLength(4000);
            entity.HasIndex(p => p.MedicalRecordNumber).IsUnique();
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Username).HasMaxLength(100).IsRequired();
            entity.Property(u => u.Email).HasMaxLength(256).IsRequired();
            entity.Property(u => u.Role).HasMaxLength(100).IsRequired();
            entity.Property(u => u.PasswordHash).HasMaxLength(100).IsRequired();
            entity.Property(u => u.FirstName).HasMaxLength(100);
            entity.Property(u => u.LastName).HasMaxLength(100);
            entity.Property(u => u.PhoneNumber).HasMaxLength(20);
            entity.Property(u => u.AddressLine1).HasMaxLength(200);
            entity.Property(u => u.City).HasMaxLength(100);
            entity.Property(u => u.PostalCode).HasMaxLength(20);
            entity.Property(u => u.Country).HasMaxLength(100);
            entity.Property(u => u.Specialization).HasMaxLength(200);
            entity.Property(u => u.LicenseNumber).HasMaxLength(100);
            entity.Property(u => u.Bio).HasMaxLength(1000);
            entity.Property(u => u.CalendarFeedTokenHash).HasMaxLength(64);
            entity.HasIndex(u => u.Username).IsUnique();
            entity.HasIndex(u => u.CalendarFeedTokenHash).IsUnique();

            entity.HasOne(u => u.LinkedPatient)
                .WithMany()
                .HasForeignKey(u => u.LinkedPatientId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(u => u.LinkedPatientId, "UX_Users_LinkedPatientId").IsUnique().HasFilter("\"LinkedPatientId\" IS NOT NULL"); // see LateIndexes
            entity.HasIndex(u => u.LinkedPatientId, "IX_Users_LinkedPatientId").HasFilter("\"LinkedPatientId\" IS NOT NULL");
        });

        modelBuilder.Entity<AccountToken>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Purpose).HasMaxLength(30).IsRequired();
            entity.Property(t => t.TokenHash).HasMaxLength(64).IsRequired();
            entity.Property(t => t.Email).HasMaxLength(256);
            entity.HasIndex(t => t.TokenHash).IsUnique();
            entity.HasIndex(t => new { t.UserId, t.Purpose, t.CreatedAtUtc });
            entity.HasOne(t => t.User).WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserAuthenticator>(entity =>
        {
            entity.HasKey(a => a.UserId);
            entity.Property(a => a.Secret).HasMaxLength(200).IsRequired();
            entity.HasOne(a => a.User).WithOne().HasForeignKey<UserAuthenticator>(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<WebSession>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Id).HasMaxLength(64);
            entity.HasIndex(s => s.ExpiresAtUtc);
        });

        modelBuilder.Entity<Appointment>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.Version).IsRowVersion();
            entity.Ignore(a => a.EndsAtUtc);
            entity.Property(a => a.Status).HasMaxLength(30).IsRequired();
            entity.Property(a => a.Type).HasMaxLength(50).IsRequired();
            entity.Property(a => a.Reason).HasMaxLength(500);
            entity.Property(a => a.Notes).HasMaxLength(2000);
            entity.Property(a => a.CancelledReason).HasMaxLength(500);

            entity.HasOne(a => a.Patient)
                .WithMany()
                .HasForeignKey(a => a.PatientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.DoctorUser)
                .WithMany()
                .HasForeignKey(a => a.DoctorUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(a => a.PatientId);
            entity.HasIndex(a => a.DoctorUserId);
            entity.HasIndex(a => a.ScheduledAtUtc);
            entity.HasIndex(a => new { a.DoctorUserId, a.ScheduledAtUtc });
            entity.HasIndex(a => new { a.PatientId, a.ScheduledAtUtc });
            entity.HasIndex(a => a.ArrivedAtUtc);
        });

        modelBuilder.Entity<AppointmentStatusChange>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.FromStatus).HasMaxLength(30);
            entity.Property(c => c.ToStatus).HasMaxLength(30).IsRequired();
            entity.Property(c => c.Reason).HasMaxLength(500);
            entity.HasOne(c => c.Appointment).WithMany(a => a.StatusChanges).HasForeignKey(c => c.AppointmentId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(c => c.ChangedByUser).WithMany().HasForeignKey(c => c.ChangedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(c => new { c.AppointmentId, c.ChangedAtUtc });
        });

        modelBuilder.Entity<DoctorSchedule>(entity =>
        {
            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_DoctorSchedules_Dates", "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" >= \"EffectiveFrom\"");
                t.HasCheckConstraint("CK_DoctorSchedules_Slot", "\"SlotMinutes\" BETWEEN 5 AND 240");
            });
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Version).IsRowVersion();
            entity.HasOne(s => s.DoctorUser).WithMany().HasForeignKey(s => s.DoctorUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(s => s.Periods).WithOne(p => p.Schedule).HasForeignKey(p => p.ScheduleId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(s => s.DoctorUserId);
        });

        modelBuilder.Entity<DoctorSchedulePeriod>(entity =>
        {
            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_DoctorSchedulePeriods_Times", "\"DayOfWeek\" BETWEEN 0 AND 6 AND \"StartMinute\" >= 0 AND \"StartMinute\" < \"EndMinute\" AND \"EndMinute\" <= 1440");
            });
            entity.ToTable("DoctorSchedulePeriods");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Kind).HasMaxLength(10).IsRequired();
            entity.HasIndex(p => p.ScheduleId);
        });

        modelBuilder.Entity<DoctorDateChange>(entity =>
        {
            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_DoctorDateChanges_Dates", "\"EndDate\" >= \"StartDate\"");
                t.HasCheckConstraint("CK_DoctorDateChanges_Times", "(\"StartMinute\" IS NULL) = (\"EndMinute\" IS NULL) AND (\"StartMinute\" IS NULL OR (\"StartMinute\" >= 0 AND \"StartMinute\" < \"EndMinute\" AND \"EndMinute\" <= 1440))");
            });
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Kind).HasMaxLength(20).IsRequired();
            entity.Property(c => c.Note).HasMaxLength(500);
            entity.HasOne(c => c.DoctorUser).WithMany().HasForeignKey(c => c.DoctorUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(c => c.CreatedByUser).WithMany().HasForeignKey(c => c.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(c => new { c.DoctorUserId, c.StartDate });
        });

        modelBuilder.Entity<Notification>(entity =>
        {
            entity.HasKey(n => n.Id);
            entity.Property(n => n.Kind).HasMaxLength(40).IsRequired();
            entity.Property(n => n.Outcome).HasMaxLength(20);
            entity.Property(n => n.EventKey).HasMaxLength(100).IsRequired();
            entity.HasOne(n => n.User).WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(n => new { n.UserId, n.EventKey }, "UX_Notifications_Event").IsUnique();
            entity.HasIndex(n => new { n.UserId, n.CreatedAtUtc });
            entity.HasIndex(n => n.UserId, "IX_Notifications_Unread").HasFilter("\"ReadAtUtc\" IS NULL");
        });

        modelBuilder.Entity<NotificationMute>(entity =>
        {
            entity.HasKey(m => new { m.UserId, m.Kind });
            entity.Property(m => m.Kind).HasMaxLength(40);
            entity.HasOne(m => m.User).WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AppointmentReminder>(entity =>
        {
            entity.HasKey(r => new { r.AppointmentId, r.StartsAtUtc });
            entity.HasOne(r => r.Appointment).WithMany().HasForeignKey(r => r.AppointmentId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Version).IsRowVersion();
            entity.Property(m => m.Channel).HasMaxLength(10).IsRequired();
            entity.Property(m => m.Kind).HasMaxLength(40).IsRequired();
            entity.Property(m => m.EventKey).HasMaxLength(100).IsRequired();
            entity.Property(m => m.Status).HasMaxLength(20).IsRequired();
            entity.Property(m => m.Problem).HasMaxLength(200);
            entity.HasOne(m => m.User).WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(m => m.Patient).WithMany().HasForeignKey(m => m.PatientId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(m => new { m.EventKey, m.Channel }, "UX_OutboxMessages_Event").IsUnique();
            entity.HasIndex(m => m.NextAttemptAtUtc, "IX_OutboxMessages_Waiting").HasFilter("\"Status\" = 'Waiting'");
            entity.HasIndex(m => m.CreatedAtUtc);
        });

        modelBuilder.Entity<MessageTemplate>(entity =>
        {
            entity.HasKey(t => new { t.Kind, t.Channel });
            entity.Property(t => t.Kind).HasMaxLength(40);
            entity.Property(t => t.Channel).HasMaxLength(10);
            entity.Property(t => t.Subject).HasMaxLength(150);
            entity.Property(t => t.Text).HasMaxLength(2000).IsRequired();
            entity.HasOne(t => t.UpdatedByUser).WithMany().HasForeignKey(t => t.UpdatedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<HospitalSetting>(entity =>
        {
            entity.HasKey(s => s.Key);
            entity.Property(s => s.Key).HasMaxLength(50);
            entity.Property(s => s.Value).HasMaxLength(200);
            entity.HasOne(s => s.UpdatedByUser).WithMany().HasForeignKey(s => s.UpdatedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<HospitalProfile>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Name).HasMaxLength(150);
            entity.Property(p => p.TradingName).HasMaxLength(150);
            entity.Property(p => p.PhysicalAddress).HasMaxLength(300);
            entity.Property(p => p.PostalAddress).HasMaxLength(300);
            entity.Property(p => p.Phone).HasMaxLength(50);
            entity.Property(p => p.Email).HasMaxLength(200);
            entity.Property(p => p.Website).HasMaxLength(200);
            entity.Property(p => p.RegistrationNumber).HasMaxLength(50);
            entity.Property(p => p.TaxNumber).HasMaxLength(50);
            entity.Property(p => p.DocumentFooter).HasMaxLength(500);
            entity.Property(p => p.Currency).HasMaxLength(3);
            entity.Property(p => p.DateFormat).HasMaxLength(20);
            entity.Property(p => p.TimeFormat).HasMaxLength(20);
            entity.Property(p => p.LogoFile).HasMaxLength(100);
            entity.Property(p => p.LogoContentType).HasMaxLength(50);
            entity.HasOne(p => p.CreatedByUser).WithMany().HasForeignKey(p => p.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Invoice>().HasOne(i => i.Profile).WithMany().HasForeignKey(i => i.ProfileId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Payment>().HasOne(p => p.Profile).WithMany().HasForeignKey(p => p.ProfileId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<AppointmentVitals>(entity =>
        {
            entity.HasKey(v => v.Id);
            entity.Property(v => v.HeightCm).HasColumnType("numeric(5,2)");
            entity.Property(v => v.WeightKg).HasColumnType("numeric(6,2)");
            entity.Property(v => v.TemperatureCelsius).HasColumnType("numeric(4,1)");
            entity.Property(v => v.OxygenSaturationPct).HasColumnType("numeric(5,2)");
            entity.Property(v => v.Notes).HasMaxLength(1000);

            entity.HasOne(v => v.Appointment)
                .WithOne(a => a.PreConsultVitals)
                .HasForeignKey<AppointmentVitals>(v => v.AppointmentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(v => v.RecordedByUser)
                .WithMany()
                .HasForeignKey(v => v.RecordedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(v => v.AppointmentId).IsUnique();
        });

        modelBuilder.Entity<ClinicalEncounter>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.EncounterType).HasMaxLength(50).IsRequired();
            entity.Property(e => e.ChiefComplaint).HasMaxLength(500);
            entity.Property(e => e.HistoryOfPresentIllness).HasMaxLength(4000);
            entity.Property(e => e.Examination).HasMaxLength(4000);
            entity.Property(e => e.Assessment).HasMaxLength(4000);
            entity.Property(e => e.Plan).HasMaxLength(4000);
            entity.Property(e => e.FollowUpNotes).HasMaxLength(2000);

            entity.HasOne(e => e.Patient)
                .WithMany()
                .HasForeignKey(e => e.PatientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Appointment)
                .WithMany()
                .HasForeignKey(e => e.AppointmentId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.AttendingDoctor)
                .WithMany()
                .HasForeignKey(e => e.AttendingDoctorId)
                .OnDelete(DeleteBehavior.Restrict);

            // The lists open with the newest first: without these they sort the whole table for one page.
            entity.HasIndex(e => e.StartedAtUtc);
            entity.HasIndex(e => e.PatientId);
            entity.HasIndex(e => e.AppointmentId, "IX_ClinicalEncounters_AppointmentId");
            entity.HasIndex(e => e.AppointmentId, "UX_ClinicalEncounters_OpenAppointment").IsUnique()
                .HasFilter("\"AppointmentId\" IS NOT NULL AND NOT \"IsClosed\""); // see LateIndexes
        });

        modelBuilder.Entity<Diagnosis>(entity =>
        {
            entity.HasKey(d => d.Id);
            entity.Property(d => d.IcdCode).HasMaxLength(20).IsRequired();
            entity.Property(d => d.Description).HasMaxLength(500).IsRequired();
            entity.Property(d => d.DiagnosisType).HasMaxLength(20).IsRequired();

            entity.HasOne(d => d.Encounter)
                .WithMany(e => e.Diagnoses)
                .HasForeignKey(d => d.EncounterId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(d => d.EncounterId);
        });

        modelBuilder.Entity<VitalSigns>(entity =>
        {
            entity.HasKey(v => v.Id);
            entity.Property(v => v.HeightCm).HasPrecision(5, 1);
            entity.Property(v => v.WeightKg).HasPrecision(5, 1);
            entity.Property(v => v.TemperatureCelsius).HasPrecision(4, 1);
            entity.Property(v => v.OxygenSaturationPct).HasPrecision(5, 2);
            entity.Property(v => v.Notes).HasMaxLength(500);

            entity.HasOne(v => v.Encounter)
                .WithMany(e => e.VitalSigns)
                .HasForeignKey(v => v.EncounterId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(v => v.RecordedByUser)
                .WithMany()
                .HasForeignKey(v => v.RecordedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(v => v.EncounterId);
        });

        modelBuilder.Entity<Medication>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.Property(m => m.GenericName).HasMaxLength(200).IsRequired();
            entity.Property(m => m.BrandName).HasMaxLength(200);
            entity.Property(m => m.Form).HasMaxLength(50).IsRequired();
            entity.Property(m => m.Strength).HasMaxLength(50);
            entity.Property(m => m.RouteOfAdministration).HasMaxLength(50);
            entity.HasIndex(m => m.GenericName);
            entity.HasOne(m => m.InventoryItem).WithMany().HasForeignKey(m => m.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.InventoryItemId);
        });

        modelBuilder.Entity<Prescription>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Version).IsRowVersion();
            entity.Property(p => p.Dose).HasMaxLength(100).IsRequired();
            entity.Property(p => p.Frequency).HasMaxLength(100).IsRequired();
            entity.Property(p => p.Instructions).HasMaxLength(1000);
            entity.Property(p => p.Status).HasMaxLength(30).IsRequired();

            entity.HasOne(p => p.Encounter)
                .WithMany()
                .HasForeignKey(p => p.EncounterId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.Patient)
                .WithMany()
                .HasForeignKey(p => p.PatientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.Medication)
                .WithMany()
                .HasForeignKey(p => p.MedicationId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.PrescribedByUser)
                .WithMany()
                .HasForeignKey(p => p.PrescribedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.DispensedByUser)
                .WithMany()
                .HasForeignKey(p => p.DispensedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(p => p.PrescribedAtUtc);
            entity.HasIndex(p => p.PatientId);
            entity.HasIndex(p => p.EncounterId);
            entity.HasIndex(p => p.Status);
        });

        modelBuilder.Entity<PatientPortalSession>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.IpAddress).HasMaxLength(50);
            entity.Property(s => s.UserAgent).HasMaxLength(500);

            entity.HasOne(s => s.User)
                .WithMany()
                .HasForeignKey(s => s.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(s => s.Patient)
                .WithMany()
                .HasForeignKey(s => s.PatientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(s => s.UserId);
            entity.HasIndex(s => s.PatientId);
        });

        modelBuilder.Entity<PatientLinkRequest>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.FirstName).HasMaxLength(100).IsRequired();
            entity.Property(r => r.LastName).HasMaxLength(100).IsRequired();
            entity.Property(r => r.PhoneNumber).HasMaxLength(20).IsRequired();
            entity.Property(r => r.MedicalRecordNumber).HasMaxLength(32);
            entity.Property(r => r.Status).HasMaxLength(20).IsRequired();
            entity.Property(r => r.ReviewNotes).HasMaxLength(500);
            entity.Property(r => r.Version).IsRowVersion();

            entity.HasOne(r => r.User)
                .WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.Patient)
                .WithMany()
                .HasForeignKey(r => r.PatientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.ReviewedByUser)
                .WithMany()
                .HasForeignKey(r => r.ReviewedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(r => r.UserId, "UX_PatientLinkRequests_UserId_Pending")
                .IsUnique()
                .HasFilter($"\"Status\" = '{PatientLinkStatus.Pending}'");
            entity.HasIndex(r => r.Status);
        });

        modelBuilder.Entity<LabOrderPanel>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Code).HasMaxLength(50).IsRequired();
            entity.Property(p => p.Name).HasMaxLength(200).IsRequired();
            entity.Property(p => p.Category).HasMaxLength(100);
            entity.HasIndex(p => p.Code).IsUnique();
        });

        modelBuilder.Entity<LabOrder>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.Property(o => o.Priority).HasMaxLength(20).IsRequired();
            entity.Property(o => o.Status).HasMaxLength(20).IsRequired();
            entity.Property(o => o.Notes).HasMaxLength(1000);

            entity.HasOne(o => o.Encounter)
                .WithMany()
                .HasForeignKey(o => o.EncounterId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(o => o.Patient)
                .WithMany()
                .HasForeignKey(o => o.PatientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(o => o.OrderedByUser)
                .WithMany()
                .HasForeignKey(o => o.OrderedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(o => o.ReviewedByUser)
                .WithMany()
                .HasForeignKey(o => o.ReviewedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(o => o.Panel)
                .WithMany()
                .HasForeignKey(o => o.PanelId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(o => o.OrderedAtUtc);
            entity.HasIndex(o => o.PatientId);
            entity.HasIndex(o => o.EncounterId);
            entity.HasIndex(o => o.Status);
        });

        modelBuilder.Entity<LabResult>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.AnalyteName).HasMaxLength(200).IsRequired();
            entity.Property(r => r.Value).HasMaxLength(200).IsRequired();
            entity.Property(r => r.Unit).HasMaxLength(50);
            entity.Property(r => r.ReferenceRange).HasMaxLength(100);
            entity.Property(r => r.Flag).HasMaxLength(10).IsRequired();

            entity.HasOne(r => r.Order)
                .WithMany(o => o.Results)
                .HasForeignKey(r => r.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(r => r.RecordedByUser)
                .WithMany()
                .HasForeignKey(r => r.RecordedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(r => r.OrderId);
        });

        modelBuilder.Entity<ImagingRequest>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Modality).HasMaxLength(50).IsRequired();
            entity.Property(r => r.BodyPart).HasMaxLength(100);
            entity.Property(r => r.ClinicalIndication).HasMaxLength(1000);
            entity.Property(r => r.Priority).HasMaxLength(20).IsRequired();
            entity.Property(r => r.Status).HasMaxLength(30).IsRequired();

            entity.HasOne(r => r.Encounter)
                .WithMany()
                .HasForeignKey(r => r.EncounterId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.Patient)
                .WithMany()
                .HasForeignKey(r => r.PatientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.RequestedByUser)
                .WithMany()
                .HasForeignKey(r => r.RequestedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.ReviewedByUser)
                .WithMany()
                .HasForeignKey(r => r.ReviewedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(r => r.RequestedAtUtc);
            entity.HasIndex(r => r.PatientId);
            entity.HasIndex(r => r.EncounterId);
            entity.HasIndex(r => r.Status);
        });

        modelBuilder.Entity<ImagingReport>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.ReportText).HasMaxLength(8000).IsRequired();
            entity.Property(r => r.Impression).HasMaxLength(2000);
            entity.Property(r => r.AttachmentPath).HasMaxLength(500);

            entity.HasOne(r => r.Request)
                .WithOne(req => req.Report)
                .HasForeignKey<ImagingReport>(r => r.RequestId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(r => r.RadiologyUser)
                .WithMany()
                .HasForeignKey(r => r.RadiologyUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.RequestId).IsUnique();
        });

        modelBuilder.Entity<ChargeItem>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Code).HasMaxLength(50).IsRequired();
            entity.Property(c => c.Description).HasMaxLength(500).IsRequired();
            entity.Property(c => c.Category).HasMaxLength(100);
            entity.Property(c => c.UnitPrice).HasPrecision(18, 2);
            entity.Property(c => c.TariffSection).HasMaxLength(20);
            entity.Property(c => c.TariffCode).HasMaxLength(20);
            entity.Property(c => c.TariffName).HasMaxLength(500);
            entity.HasIndex(c => c.Code).IsUnique();
        });

        modelBuilder.Entity<TariffSchedule>(entity =>
        {
            entity.Property(s => s.Version).IsRowVersion();
            entity.Property(s => s.Name).HasMaxLength(100);
            entity.Property(s => s.Currency).HasMaxLength(3);
            entity.Property(s => s.ExchangeRate).HasPrecision(18, 6);
            entity.Property(s => s.LastImport).HasMaxLength(500);
            entity.HasIndex(s => s.Name).IsUnique();
        });

        modelBuilder.Entity<TariffItem>(entity =>
        {
            entity.Property(i => i.Section).HasMaxLength(20);
            entity.Property(i => i.Code).HasMaxLength(20);
            entity.Property(i => i.Description).HasMaxLength(500);
            entity.Property(i => i.Continues).HasMaxLength(500);
            entity.Property(i => i.Category).HasMaxLength(200);
            entity.Property(i => i.Amount).HasPrecision(18, 4);
            entity.Property(i => i.Note).HasMaxLength(100);
            entity.Property(i => i.PlanAmounts).HasColumnType("jsonb").HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<Dictionary<string, decimal>>(v, (JsonSerializerOptions?)null) ?? new(),
                new ValueComparer<Dictionary<string, decimal>>(
                    (a, b) => a!.Count == b!.Count && !a.Except(b).Any(),
                    v => v.Aggregate(0, (hash, p) => hash ^ HashCode.Combine(p.Key, p.Value)),
                    v => new Dictionary<string, decimal>(v)));
            entity.HasOne(i => i.Schedule).WithMany().HasForeignKey(i => i.ScheduleId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(i => new { i.ScheduleId, i.Section, i.Code });
        });

        modelBuilder.Entity<InsuranceClaimLine>(entity =>
        {
            entity.Property(l => l.TariffCode).HasMaxLength(20);
            entity.Property(l => l.Description).HasMaxLength(500);
            entity.Property(l => l.Charged).HasPrecision(18, 2);
            entity.Property(l => l.Tariff).HasPrecision(18, 2);
            entity.Property(l => l.Note).HasMaxLength(200);
            entity.HasOne<InsuranceClaim>().WithMany(c => c.Lines).HasForeignKey(l => l.ClaimId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(l => new { l.ClaimId, l.Position }).IsUnique();
        });

        modelBuilder.Entity<InsuranceProvider>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Name).HasMaxLength(200).IsRequired();
            entity.Property(p => p.ContactPhone).HasMaxLength(30);
            entity.Property(p => p.ContactEmail).HasMaxLength(256);
            entity.Property(p => p.Address).HasMaxLength(500);
        });

        modelBuilder.Entity<InsuranceProviderTariff>(entity =>
        {
            entity.HasKey(t => new { t.ProviderId, t.TariffScheduleId });
            entity.HasOne<InsuranceProvider>().WithMany(p => p.Tariffs).HasForeignKey(t => t.ProviderId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(t => t.TariffSchedule).WithMany().HasForeignKey(t => t.TariffScheduleId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PatientInsurance>(entity =>
        {
            entity.Property(pi => pi.Plan).HasMaxLength(50);
            entity.HasKey(pi => pi.Id);
            entity.Property(pi => pi.PolicyNumber).HasMaxLength(100).IsRequired();
            entity.Property(pi => pi.GroupNumber).HasMaxLength(100);

            entity.HasOne(pi => pi.Patient)
                .WithMany()
                .HasForeignKey(pi => pi.PatientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(pi => pi.Provider)
                .WithMany()
                .HasForeignKey(pi => pi.ProviderId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(pi => pi.PatientId);
        });

        modelBuilder.Entity<Invoice>(entity =>
        {
            entity.Property(x => x.Version).IsRowVersion();
            entity.HasKey(i => i.Id);
            entity.Property(i => i.InvoiceNumber).HasMaxLength(50).IsRequired();
            entity.Property(i => i.Status).HasMaxLength(30).IsRequired();
            entity.Property(i => i.SubtotalAmount).HasPrecision(18, 2);
            entity.Property(i => i.DiscountAmount).HasPrecision(18, 2);
            entity.Property(i => i.TaxAmount).HasPrecision(18, 2);
            entity.Property(i => i.TotalAmount).HasPrecision(18, 2);
            entity.Property(i => i.PaidAmount).HasPrecision(18, 2);
            entity.Property(i => i.CreditedAmount).HasPrecision(18, 2).HasDefaultValue(0m); // an earlier release does not know it
            entity.HasOne(i => i.Department).WithMany().HasForeignKey(i => i.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(i => i.Notes).HasMaxLength(1000);
            entity.HasIndex(i => i.InvoiceNumber).IsUnique();

            entity.HasOne(i => i.Patient)
                .WithMany()
                .HasForeignKey(i => i.PatientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(i => i.Encounter)
                .WithMany()
                .HasForeignKey(i => i.EncounterId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(i => i.CreatedByUser)
                .WithMany()
                .HasForeignKey(i => i.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(i => i.CreatedAtUtc);
            entity.HasIndex(i => i.PatientId);
            entity.HasIndex(i => i.Status);
        });

        modelBuilder.Entity<InvoiceLineItem>(entity =>
        {
            entity.HasKey(li => li.Id);
            entity.Property(li => li.Description).HasMaxLength(500).IsRequired();
            entity.Property(li => li.UnitPrice).HasPrecision(18, 2);
            entity.Property(li => li.TotalPrice).HasPrecision(18, 2);

            entity.HasOne(li => li.Invoice)
                .WithMany(i => i.LineItems)
                .HasForeignKey(li => li.InvoiceId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(li => li.ChargeItem)
                .WithMany()
                .HasForeignKey(li => li.ChargeItemId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(li => li.InvoiceId);
        });

        modelBuilder.Entity<AutomaticPrice>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Source).HasMaxLength(20);
            entity.Property(p => p.SourceKey).HasMaxLength(50);
            entity.HasOne(p => p.ChargeItem).WithMany().HasForeignKey(p => p.ChargeItemId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(p => new { p.Source, p.SourceKey }, "UX_AutomaticPrices_Source_SourceKey").IsUnique();
        });

        modelBuilder.Entity<VisitCharge>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Version).IsRowVersion();
            entity.Property(c => c.Source).HasMaxLength(20);
            entity.Property(c => c.PriceKey).HasMaxLength(50);
            entity.Property(c => c.Description).HasMaxLength(300);
            entity.Property(c => c.Status).HasMaxLength(30);
            entity.HasOne(c => c.Encounter).WithMany().HasForeignKey(c => c.EncounterId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(c => c.Patient).WithMany().HasForeignKey(c => c.PatientId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(c => c.Invoice).WithMany().HasForeignKey(c => c.InvoiceId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<InvoiceLineItem>().WithMany().HasForeignKey(c => c.InvoiceLineItemId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<User>().WithMany().HasForeignKey(c => c.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(c => new { c.Source, c.SourceId }, "UX_VisitCharges_Source_SourceId").IsUnique();
            entity.HasIndex(c => c.CreatedAtUtc, "IX_VisitCharges_ToDecide").HasFilter("\"Status\" IN ('Open', 'CancelledAfterIssue')");
            entity.HasIndex(c => c.InvoiceId);
            entity.HasIndex(x => x.InvoiceLineItemId);
        });

        modelBuilder.Entity<Payment>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Amount).HasPrecision(18, 2);
            entity.Property(p => p.Method).HasMaxLength(30).IsRequired();
            entity.Property(p => p.Currency).HasMaxLength(3);
            entity.Property(p => p.CurrencyAmount).HasPrecision(18, 2);
            entity.Property(p => p.ExchangeRate).HasPrecision(18, 6);
            entity.Property(p => p.ReferenceNumber).HasMaxLength(100);
            entity.Property(p => p.Notes).HasMaxLength(500);

            entity.HasOne(p => p.Invoice)
                .WithMany(i => i.Payments)
                .HasForeignKey(p => p.InvoiceId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.RecordedByUser)
                .WithMany()
                .HasForeignKey(p => p.RecordedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.Shift).WithMany().HasForeignKey(p => p.ShiftId).OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(p => p.InvoiceId);
            entity.HasIndex(p => p.PaidAtUtc);
        });

        modelBuilder.Entity<Refund>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Id).ValueGeneratedNever();
            entity.Property(r => r.Version).IsRowVersion();
            entity.Property(r => r.Number).HasMaxLength(30);
            entity.Property(r => r.Kind).HasMaxLength(20);
            entity.Property(r => r.Status).HasMaxLength(20);
            entity.Property(r => r.Amount).HasPrecision(18, 2);
            entity.Property(r => r.CurrencyAmount).HasPrecision(18, 2);
            entity.Property(r => r.Reason).HasMaxLength(500);
            entity.Property(r => r.DecisionNote).HasMaxLength(500);
            entity.Property(r => r.ReturnMethod).HasMaxLength(30);
            entity.Property(r => r.ReturnReference).HasMaxLength(100);
            entity.Property(r => r.CloseNote).HasMaxLength(500);
            entity.HasOne(r => r.Invoice).WithMany(i => i.Refunds).HasForeignKey(r => r.InvoiceId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(r => r.Payment).WithMany().HasForeignKey(r => r.PaymentId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(r => r.RequestedByUser).WithMany().HasForeignKey(r => r.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(r => r.DecidedByUser).WithMany().HasForeignKey(r => r.DecidedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(r => r.ClosedByUser).WithMany().HasForeignKey(r => r.ClosedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(r => r.Shift).WithMany().HasForeignKey(r => r.ShiftId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(r => r.Profile).WithMany().HasForeignKey(r => r.ProfileId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(r => r.Number).IsUnique();
            entity.HasIndex(r => new { r.Status, r.RequestedAtUtc });
            entity.ToTable(t => t.HasCheckConstraint("CK_Refunds_Amount", "\"Amount\" > 0"));
        });

        modelBuilder.Entity<PaymentAdjustment>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.Kind).HasMaxLength(20);
            entity.Property(a => a.Amount).HasPrecision(18, 2);
            entity.HasOne(a => a.Payment).WithMany(p => p.Adjustments).HasForeignKey(a => a.PaymentId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(a => a.Invoice).WithMany(i => i.Adjustments).HasForeignKey(a => a.InvoiceId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(a => a.Refund).WithMany().HasForeignKey(a => a.RefundId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(a => a.Shift).WithMany().HasForeignKey(a => a.ShiftId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(a => a.CreatedByUser).WithMany().HasForeignKey(a => a.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(a => new { a.RefundId, a.Kind }).IsUnique(); // a refund can never count twice
            entity.HasIndex(a => a.CreatedAtUtc);
        });

        modelBuilder.Entity<CreditNote>(entity =>
        {
            entity.HasKey(n => n.Id);
            entity.Property(n => n.Id).ValueGeneratedNever();
            entity.Property(n => n.Version).IsRowVersion();
            entity.Property(n => n.Number).HasMaxLength(30);
            entity.Property(n => n.Cause).HasMaxLength(30);
            entity.Property(n => n.Reason).HasMaxLength(500);
            entity.Property(n => n.Status).HasMaxLength(20);
            entity.Property(n => n.DecisionNote).HasMaxLength(500);
            entity.Property(n => n.Amount).HasPrecision(18, 2);
            entity.HasOne(n => n.Invoice).WithMany(i => i.CreditNotes).HasForeignKey(n => n.InvoiceId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(n => n.RequestedByUser).WithMany().HasForeignKey(n => n.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(n => n.DecidedByUser).WithMany().HasForeignKey(n => n.DecidedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(n => n.Profile).WithMany().HasForeignKey(n => n.ProfileId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(n => n.Number).IsUnique();
            entity.HasIndex(n => new { n.Status, n.RequestedAtUtc });
            entity.ToTable(t => t.HasCheckConstraint("CK_CreditNotes_Amount", "\"Amount\" > 0"));
        });

        modelBuilder.Entity<CreditNoteLine>(entity =>
        {
            entity.HasKey(l => l.Id);
            entity.Property(l => l.Id).ValueGeneratedNever();
            entity.Property(l => l.Amount).HasPrecision(18, 2);
            entity.HasOne(l => l.CreditNote).WithMany(n => n.Lines).HasForeignKey(l => l.CreditNoteId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(l => l.InvoiceLineItem).WithMany().HasForeignKey(l => l.InvoiceLineItemId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(l => new { l.CreditNoteId, l.InvoiceLineItemId }).IsUnique();
            entity.ToTable(t => t.HasCheckConstraint("CK_CreditNoteLines_Amount", "\"Amount\" > 0"));
        });

        modelBuilder.Entity<ExchangeRate>(entity =>
        {
            entity.Property(r => r.BaseCurrency).HasMaxLength(3);
            entity.Property(r => r.Currency).HasMaxLength(3);
            entity.Property(r => r.Rate).HasPrecision(18, 6);
            entity.HasOne(r => r.SetByUser).WithMany().HasForeignKey(r => r.SetByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(r => new { r.BaseCurrency, r.Currency, r.Day });
        });

        modelBuilder.Entity<ShiftCurrencyCash>(entity =>
        {
            entity.HasKey(c => new { c.ShiftId, c.Currency });
            entity.Property(c => c.Currency).HasMaxLength(3);
            entity.Property(c => c.Opening).HasPrecision(18, 2);
            entity.Property(c => c.Expected).HasPrecision(18, 2);
            entity.Property(c => c.Counted).HasPrecision(18, 2);
            entity.HasOne<CashierShift>().WithMany(s => s.OtherCash).HasForeignKey(c => c.ShiftId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CashierShift>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Id).ValueGeneratedNever();
            entity.Property(s => s.Version).IsRowVersion();
            entity.Property(s => s.Status).HasMaxLength(20);
            entity.Property(s => s.OpeningCash).HasPrecision(18, 2);
            entity.Property(s => s.ExpectedCash).HasPrecision(18, 2);
            entity.Property(s => s.CountedCash).HasPrecision(18, 2);
            entity.Property(s => s.VarianceExplanation).HasMaxLength(500);
            entity.Property(s => s.ReviewNote).HasMaxLength(500);
            entity.HasOne(s => s.User).WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(s => s.ReviewedByUser).WithMany().HasForeignKey(s => s.ReviewedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(s => s.UserId, "UX_CashierShifts_OneOpen").IsUnique().HasFilter("\"Status\" = 'Open'");
            entity.HasIndex(s => s.OpenedAtUtc);
        });

        modelBuilder.Entity<InsuranceClaim>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.ClaimNumber).HasMaxLength(100).IsRequired();
            entity.Property(c => c.Status).HasMaxLength(30).IsRequired();
            entity.Property(c => c.ApprovedAmount).HasPrecision(18, 2);
            entity.Property(c => c.RejectionReason).HasMaxLength(500);
            entity.Property(c => c.TariffName).HasMaxLength(100);
            entity.Property(c => c.Plan).HasMaxLength(50);

            entity.HasOne(c => c.Invoice)
                .WithMany(i => i.Claims)
                .HasForeignKey(c => c.InvoiceId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(c => c.PatientInsurance)
                .WithMany()
                .HasForeignKey(c => c.PatientInsuranceId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(c => c.InvoiceId);
            entity.HasIndex(c => c.ClaimNumber).IsUnique();
        });

        modelBuilder.Entity<Supplier>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Name).HasMaxLength(200).IsRequired();
            entity.Property(s => s.ContactName).HasMaxLength(100);
            entity.Property(s => s.ContactPhone).HasMaxLength(30);
            entity.Property(s => s.ContactEmail).HasMaxLength(256);
            entity.Property(s => s.Address).HasMaxLength(500);
        });

        modelBuilder.Entity<PurchaseOrder>(entity =>
        {
            entity.Property(x => x.Version).IsRowVersion();
            entity.HasKey(p => p.Id);
            entity.Property(p => p.OrderNumber).HasMaxLength(30).IsRequired();
            entity.Property(p => p.Status).HasMaxLength(30).IsRequired();
            entity.Property(p => p.Notes).HasMaxLength(1000);

            entity.HasOne(p => p.Supplier)
                .WithMany(s => s.PurchaseOrders)
                .HasForeignKey(p => p.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.OrderedByUser)
                .WithMany()
                .HasForeignKey(p => p.OrderedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(p => p.OrderNumber).IsUnique();
            entity.HasIndex(p => p.SupplierId);
            entity.HasIndex(p => p.Status);
        });

        modelBuilder.Entity<PurchaseOrderLine>(entity =>
        {
            entity.HasKey(l => l.Id);
            entity.Property(l => l.Description).HasMaxLength(500).IsRequired();
            entity.Property(l => l.UnitCost).HasPrecision(18, 2);
            entity.Property(l => l.TotalCost).HasPrecision(18, 2);

            entity.HasOne(l => l.PurchaseOrder)
                .WithMany(p => p.Lines)
                .HasForeignKey(l => l.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(l => l.InventoryItem)
                .WithMany()
                .HasForeignKey(l => l.InventoryItemId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(l => l.PurchaseOrderId);
        });

        modelBuilder.Entity<GoodsReceipt>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Notes).HasMaxLength(1000);

            entity.HasOne(r => r.PurchaseOrder)
                .WithMany(p => p.Receipts)
                .HasForeignKey(r => r.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.ReceivedByUser)
                .WithMany()
                .HasForeignKey(r => r.ReceivedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(r => r.PurchaseOrderId);
        });

        modelBuilder.Entity<GoodsReceiptLine>(entity =>
        {
            entity.HasKey(l => l.Id);

            entity.HasOne(l => l.Receipt)
                .WithMany(r => r.Lines)
                .HasForeignKey(l => l.GoodsReceiptId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(l => l.PurchaseOrderLine)
                .WithMany()
                .HasForeignKey(l => l.PurchaseOrderLineId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.GoodsReceiptId);
        });

        modelBuilder.Entity<InventoryCategory>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Name).HasMaxLength(100).IsRequired();
            entity.Property(c => c.Description).HasMaxLength(500);
            entity.HasIndex(c => c.Name).IsUnique();
        });

        modelBuilder.Entity<InventoryItem>(entity =>
        {
            entity.Property(x => x.Version).IsRowVersion();
            entity.HasKey(i => i.Id);
            entity.Property(i => i.Code).HasMaxLength(50).IsRequired();
            entity.Property(i => i.Name).HasMaxLength(200).IsRequired();
            entity.Property(i => i.Description).HasMaxLength(500);
            entity.Property(i => i.Unit).HasMaxLength(50).IsRequired();
            entity.Property(i => i.UnitCost).HasPrecision(18, 2);

            entity.HasOne(i => i.Category)
                .WithMany(c => c.Items)
                .HasForeignKey(i => i.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(i => i.Code).IsUnique();
            entity.HasIndex(i => i.CategoryId);
        });

        modelBuilder.Entity<StockTransaction>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Type).HasMaxLength(20).IsRequired();
            entity.Property(t => t.ReferenceType).HasMaxLength(50);
            entity.Property(t => t.Notes).HasMaxLength(500);

            entity.HasOne(t => t.Item)
                .WithMany(i => i.Transactions)
                .HasForeignKey(t => t.ItemId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(t => t.PerformedByUser)
                .WithMany()
                .HasForeignKey(t => t.PerformedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.Batch).WithMany().HasForeignKey(t => t.BatchId).OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(t => t.ItemId);
            entity.HasIndex(t => t.TransactedAtUtc);
            entity.HasIndex(x => x.BatchId);
        });

        modelBuilder.Entity<StockBatch>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.Property(b => b.Version).IsRowVersion();
            entity.Property(b => b.BatchNumber).HasMaxLength(64);
            entity.HasOne(b => b.Item).WithMany().HasForeignKey(b => b.ItemId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(b => new { b.ItemId, b.BatchNumber }, "UX_StockBatches_ItemId_BatchNumber").IsUnique();
            entity.HasIndex(b => b.ExpiryDate).HasFilter("\"Quantity\" > 0");
            entity.ToTable(t => t.HasCheckConstraint("CK_StockBatches_Quantity", "\"Quantity\" >= 0"));
        });

        modelBuilder.Entity<StockShortage>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Version).IsRowVersion();
            entity.Property(s => s.Reason).HasMaxLength(500);
            entity.Property(s => s.Resolution).HasMaxLength(500);
            entity.HasOne(s => s.Item).WithMany().HasForeignKey(s => s.ItemId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(s => s.Prescription).WithMany().HasForeignKey(s => s.PrescriptionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(s => s.CreatedByUser).WithMany().HasForeignKey(s => s.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(s => s.ResolvedByUser).WithMany().HasForeignKey(s => s.ResolvedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(s => s.PrescriptionId, "UX_StockShortages_PrescriptionId").IsUnique();
            entity.HasIndex(s => s.ItemId, "IX_StockShortages_Open").HasFilter("\"ResolvedAtUtc\" IS NULL");
        });

        modelBuilder.Entity<Ward>(entity =>
        {
            entity.HasKey(w => w.Id);
            entity.Property(w => w.Name).HasMaxLength(100).IsRequired();
            entity.Property(w => w.WardType).HasMaxLength(30).IsRequired();
        });

        modelBuilder.Entity<Bed>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.Property(b => b.BedNumber).HasMaxLength(20).IsRequired();
            entity.Property(b => b.BedType).HasMaxLength(30).IsRequired();
            entity.Property(b => b.Status).HasMaxLength(30).IsRequired();

            entity.HasOne(b => b.Ward)
                .WithMany(w => w.Beds)
                .HasForeignKey(b => b.WardId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(b => new { b.WardId, b.BedNumber }).IsUnique();
        });

        modelBuilder.Entity<Admission>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.Version).IsRowVersion();
            entity.Property(a => a.Status).HasMaxLength(30);
            entity.Property(a => a.Reason).HasMaxLength(500);
            entity.Property(a => a.DischargeType).HasMaxLength(50);
            entity.Property(a => a.FinalDiagnosis).HasMaxLength(1000);
            entity.Property(a => a.HospitalCourse).HasMaxLength(8000);
            entity.Property(a => a.ConditionAtDischarge).HasMaxLength(1000);
            entity.Property(a => a.DischargeMedication).HasMaxLength(4000);
            entity.Property(a => a.FollowUp).HasMaxLength(2000);
            entity.HasOne(a => a.Patient).WithMany().HasForeignKey(a => a.PatientId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(a => a.Encounter).WithMany().HasForeignKey(a => a.EncounterId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(a => a.AdmittedByUser).WithMany().HasForeignKey(a => a.AdmittedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(a => a.ApprovedByUser).WithMany().HasForeignKey(a => a.ApprovedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(a => a.LeftRecordedByUser).WithMany().HasForeignKey(a => a.LeftRecordedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(a => a.EncounterId, "UX_Admissions_EncounterId").IsUnique();
            entity.HasIndex(a => a.PatientId, "IX_Admissions_PatientId");
            entity.HasIndex(a => a.PatientId, "UX_Admissions_PatientId_Current").IsUnique().HasFilter("\"LeftAtUtc\" IS NULL");
        });

        modelBuilder.Entity<AdmissionNote>(entity =>
        {
            entity.HasKey(n => n.Id);
            entity.Property(n => n.Kind).HasMaxLength(20);
            entity.Property(n => n.Text).HasMaxLength(4000);
            entity.HasOne(n => n.Admission).WithMany().HasForeignKey(n => n.AdmissionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(n => n.CreatedByUser).WithMany().HasForeignKey(n => n.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(n => new { n.AdmissionId, n.CreatedAtUtc });
        });

        modelBuilder.Entity<MedicationSchedule>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Times).HasMaxLength(100);
            entity.HasOne(s => s.Prescription).WithMany().HasForeignKey(s => s.PrescriptionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(s => s.CreatedByUser).WithMany().HasForeignKey(s => s.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.PrescriptionId);
        });

        modelBuilder.Entity<MedicationDose>(entity =>
        {
            entity.HasIndex(d => d.PrescriptionId);
            entity.HasIndex(d => new { d.PrescriptionId, d.DueAtUtc }, "UX_MedicationDoses_PrescriptionId_DueAtUtc").IsUnique()
                .HasFilter("\"VoidedAtUtc\" IS NULL AND \"DueAtUtc\" IS NOT NULL");
            entity.HasKey(d => d.Id);
            entity.Property(d => d.Status).HasMaxLength(20);
            entity.Property(d => d.Remark).HasMaxLength(500);
            entity.Property(d => d.VoidReason).HasMaxLength(500);
            entity.HasOne(d => d.Prescription).WithMany().HasForeignKey(d => d.PrescriptionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(d => d.RecordedByUser).WithMany().HasForeignKey(d => d.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(d => d.VoidedByUser).WithMany().HasForeignKey(d => d.VoidedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BedAllocation>(entity =>
        {
            entity.HasIndex(a => a.BedId, "IX_BedAllocations_BedId");
            entity.HasIndex(a => a.BedId, "IX_BedAllocations_BedId_Active").IsUnique().HasFilter("\"DischargedAtUtc\" IS NULL");
            entity.HasKey(a => a.Id);
            entity.Property(a => a.DischargeReason).HasMaxLength(500);

            entity.HasOne(a => a.Bed)
                .WithMany(b => b.Allocations)
                .HasForeignKey(a => a.BedId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Patient)
                .WithMany()
                .HasForeignKey(a => a.PatientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Encounter)
                .WithMany()
                .HasForeignKey(a => a.EncounterId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(a => a.AdmittedByUser)
                .WithMany()
                .HasForeignKey(a => a.AdmittedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.DischargedByUser)
                .WithMany()
                .HasForeignKey(a => a.DischargedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.TransferredToBed)
                .WithMany()
                .HasForeignKey(a => a.TransferredToBedId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(a => a.PatientId);
            entity.HasIndex(x => x.EncounterId);
        });

        modelBuilder.Entity<AuditEntry>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.EntityType).HasMaxLength(AuditEntityTypeMaxLength).IsRequired();
            entity.Property(a => a.Action).HasMaxLength(50).IsRequired();
            entity.Property(a => a.Details).HasMaxLength(AuditDetailsMaxLength);
            entity.Property(a => a.PerformedByUsername).HasMaxLength(AuditUsernameMaxLength);
            entity.Property(a => a.IpAddress).HasMaxLength(AuditIpAddressMaxLength);

            entity.HasIndex(a => a.EntityType);
            entity.HasIndex(a => a.PerformedByUserId);
            entity.HasIndex(a => a.PerformedAtUtc).IsDescending();
        });

        modelBuilder.Entity<Room>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Name).HasMaxLength(200).IsRequired();
            entity.Property(r => r.RoomNumber).HasMaxLength(20).IsRequired();
            entity.Property(r => r.RoomType).HasMaxLength(50).IsRequired();
            entity.Property(r => r.Building).HasMaxLength(100);
            entity.Property(r => r.Notes).HasMaxLength(500);
            entity.HasIndex(r => r.RoomNumber).IsUnique();
        });

        modelBuilder.Entity<Equipment>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Code).HasMaxLength(50).IsRequired();
            entity.Property(e => e.EquipmentType).HasMaxLength(100).IsRequired();
            entity.Property(e => e.SerialNumber).HasMaxLength(100);
            entity.Property(e => e.Manufacturer).HasMaxLength(200);
            entity.Property(e => e.Model).HasMaxLength(200);
            entity.Property(e => e.Status).HasMaxLength(30).IsRequired();
            entity.Property(e => e.Notes).HasMaxLength(500);
            entity.HasIndex(e => e.Code).IsUnique();

            entity.HasOne(e => e.LocationRoom)
                .WithMany()
                .HasForeignKey(e => e.LocationRoomId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(x => x.LocationRoomId);
        });

        modelBuilder.Entity<MaintenanceRequest>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Title).HasMaxLength(200).IsRequired();
            entity.Property(m => m.Description).HasMaxLength(2000).IsRequired();
            entity.Property(m => m.RequestType).HasMaxLength(30).IsRequired();
            entity.Property(m => m.Priority).HasMaxLength(20).IsRequired();
            entity.Property(m => m.Status).HasMaxLength(20).IsRequired();
            entity.Property(m => m.ResolutionNotes).HasMaxLength(2000);

            entity.HasOne(m => m.Room)
                .WithMany(r => r.MaintenanceRequests)
                .HasForeignKey(m => m.RoomId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(m => m.Equipment)
                .WithMany(e => e.MaintenanceRequests)
                .HasForeignKey(m => m.EquipmentId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(m => m.RequestedByUser)
                .WithMany()
                .HasForeignKey(m => m.RequestedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(m => m.AssignedToUser)
                .WithMany()
                .HasForeignKey(m => m.AssignedToUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(m => m.Status);
            entity.HasIndex(m => m.RequestedAtUtc).IsDescending();
        });

        modelBuilder.Entity<QualityIncident>(entity =>
        {
            entity.HasKey(q => q.Id);
            entity.Property(q => q.Title).HasMaxLength(200).IsRequired();
            entity.Property(q => q.Description).HasMaxLength(2000).IsRequired();
            entity.Property(q => q.IncidentType).HasMaxLength(50).IsRequired();
            entity.Property(q => q.Severity).HasMaxLength(20).IsRequired();
            entity.Property(q => q.Status).HasMaxLength(30).IsRequired();
            entity.Property(q => q.Location).HasMaxLength(200);
            entity.Property(q => q.RootCause).HasMaxLength(2000);
            entity.Property(q => q.CorrectiveAction).HasMaxLength(2000);

            entity.HasOne(q => q.ReportedByUser)
                .WithMany()
                .HasForeignKey(q => q.ReportedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(q => q.AssignedToUser)
                .WithMany()
                .HasForeignKey(q => q.AssignedToUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(q => q.Patient)
                .WithMany()
                .HasForeignKey(q => q.PatientId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(q => q.Status);
            entity.HasIndex(q => q.OccurredAtUtc).IsDescending();
        });

        modelBuilder.Entity<PatientFeedback>(entity =>
        {
            entity.HasKey(f => f.Id);
            entity.Property(f => f.Comments).HasMaxLength(2000);

            entity.HasOne(f => f.Patient)
                .WithMany()
                .HasForeignKey(f => f.PatientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(f => f.Appointment)
                .WithMany()
                .HasForeignKey(f => f.AppointmentId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(f => f.PatientId);
            entity.HasIndex(f => f.SubmittedAtUtc).IsDescending();
        });

        modelBuilder.Entity<Department>(entity =>
        {
            entity.HasKey(d => d.Id);
            entity.Property(d => d.Name).HasMaxLength(200).IsRequired();
            entity.Property(d => d.Description).HasMaxLength(1000);
            entity.HasIndex(d => d.Name).IsUnique();

            entity.HasOne(d => d.HeadUser)
                .WithMany()
                .HasForeignKey(d => d.HeadUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<EmployeeRecord>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.EmployeeNumber).HasMaxLength(50).IsRequired();
            entity.Property(e => e.JobTitle).HasMaxLength(200).IsRequired();
            entity.Property(e => e.EmploymentType).HasMaxLength(30).IsRequired();
            entity.Property(e => e.Status).HasMaxLength(20).IsRequired();
            entity.Property(e => e.Notes).HasMaxLength(2000);
            entity.Property(e => e.Salary).HasPrecision(18, 2);
            entity.HasIndex(e => e.EmployeeNumber).IsUnique();
            entity.HasIndex(e => e.UserId).IsUnique();

            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Department)
                .WithMany(d => d.Employees)
                .HasForeignKey(e => e.DepartmentId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => e.DepartmentId);
        });

        modelBuilder.Entity<LeaveRequest>(entity =>
        {
            entity.HasKey(l => l.Id);
            entity.Property(l => l.LeaveType).HasMaxLength(30).IsRequired();
            entity.Property(l => l.Status).HasMaxLength(20).IsRequired();
            entity.Property(l => l.Reason).HasMaxLength(1000);
            entity.Property(l => l.ReviewNotes).HasMaxLength(1000);

            entity.HasOne(l => l.EmployeeRecord)
                .WithMany(e => e.LeaveRequests)
                .HasForeignKey(l => l.EmployeeRecordId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(l => l.ReviewedByUser)
                .WithMany()
                .HasForeignKey(l => l.ReviewedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(l => l.Status);
            entity.HasIndex(l => l.EmployeeRecordId);
        });

        BaselineNames.Apply(modelBuilder);
    }
}
