using HospitalMS.Business.Email;
using HospitalMS.Business.Repositories;
using HospitalMS.Business.Services;
using HospitalMS.Business.Sms;
using HospitalMS.Common.Audit;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Storage;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HospitalMS.Business;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddHospitalDataAccess(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<HospitalDbContext>((serviceProvider, options) =>
        {
            var connectionString = configuration.GetConnectionString("hospitalms")
                ?? configuration.GetConnectionString("postgres")
                ?? configuration.GetConnectionString("HospitalDb");

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                options.UseInMemoryDatabase("HospitalMS");
            }
            else
            {
                options.UseNpgsql(connectionString,
                    x => x.MigrationsAssembly("HospitalMS.Data"));
            }

            var auditInterceptor = serviceProvider.GetService<AuditInterceptor>();
            if (auditInterceptor is not null)
            {
                options.AddInterceptors(auditInterceptor);
            }
        });

        return services;
    }

    public static IServiceCollection AddHospitalBusinessServices(this IServiceCollection services)
    {
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddSingleton<HospitalConfig>();
        services.AddScoped(sp => sp.GetRequiredService<HospitalConfig>().Clock);
        services.AddScoped(sp => sp.GetRequiredService<HospitalConfig>().Identity);
        services.AddScoped(sp => sp.GetRequiredService<HospitalConfig>().Policy);
        services.AddScoped<IHospitalSettingsService, HospitalSettingsService>();
        services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
        services.AddScoped<IPatientService, PatientService>();
        services.AddScoped<IPatientRecordService, PatientRecordService>();
        services.AddScoped<IAdmissionService, AdmissionService>();
        services.AddScoped<IMedicationRoundService, MedicationRoundService>();
        services.AddScoped<IVisitChargeService, VisitChargeService>();
        services.AddScoped<IUserService, UserService>();
        services.AddSingleton(sp => EmailOptions.FromConfiguration(sp.GetRequiredService<IConfiguration>(), sp.GetRequiredService<IHostEnvironment>()));
        services.AddSingleton(sp => AccountOptions.FromConfiguration(
            sp.GetRequiredService<IConfiguration>(), sp.GetRequiredService<IHostEnvironment>(), sp.GetRequiredService<EmailOptions>()));
        services.AddSingleton<IEmailSender, EmailSender>();
        services.AddSingleton<AccountMailQueue>();
        services.AddSingleton(sp => SmsOptions.FromConfiguration(sp.GetRequiredService<IConfiguration>(), sp.GetRequiredService<IHostEnvironment>()));
        services.TryAddSingleton<ISmsSender, SmsSender>(); // unless a provider was registered before
        services.AddSingleton<MessageSignal>();
        services.AddScoped<IMessageDeliveryService, MessageDeliveryService>();
        services.AddScoped<IAppointmentReminderService, AppointmentReminderService>();
        services.AddScoped<IMessageAdminService, MessageAdminService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IAccountRecoveryService, AccountRecoveryService>();
        services.AddScoped<ISecondFactorService, SecondFactorService>();
        services.AddScoped<IAccountAdminService, AccountAdminService>();
        services.AddSingleton(sp => SchedulingOptions.FromConfiguration(sp.GetRequiredService<IConfiguration>()));
        services.AddScoped<IAvailabilityService, AvailabilityService>();
        services.AddScoped<IDoctorScheduleService, DoctorScheduleService>();
        services.AddScoped<IAppointmentScheduler, AppointmentScheduler>();
        services.AddScoped<AppointmentOverlapGuard>();
        services.AddScoped<IAppointmentService, AppointmentService>();
        services.AddScoped<IVisitQueueService, VisitQueueService>();
        services.AddScoped<IResultReviewService, ResultReviewService>();
        services.AddSingleton<IBackupStatusService, BackupStatusService>();
        services.AddScoped<IAttentionService, AttentionService>();
        services.AddScoped<IPatientTimelineService, PatientTimelineService>();
        services.AddScoped<ICalendarFeedService, CalendarFeedService>();
        services.AddScoped<IEncounterService, EncounterService>();
        services.AddScoped<IMedicationService, MedicationService>();
        services.AddScoped<IPrescriptionService, PrescriptionService>();
        services.AddScoped<IPortalService, PortalService>();
        services.AddScoped<IPatientLinkService, PatientLinkService>();
        services.AddScoped<ILabService, LabService>();
        services.AddScoped<IImagingService, ImagingService>();
        services.AddScoped<IBillingService, BillingService>();
        services.AddScoped<IRefundService, RefundService>();
        services.AddScoped<ICreditNoteService, CreditNoteService>();
        services.AddScoped<ICashierService, CashierService>();
        services.AddScoped<IExchangeRateService, ExchangeRateService>();
        services.AddScoped<IFinancialReportService, FinancialReportService>();
        services.AddScoped<IInsuranceService, InsuranceService>();
        services.AddScoped<ITariffService, TariffService>();
        services.AddScoped<IBedManagementService, BedManagementService>();
        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<ISupplyChainService, SupplyChainService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IFacilitiesService, FacilitiesService>();
        services.AddScoped<IAnalyticsService, AnalyticsService>();
        services.AddScoped<IQualityService, QualityService>();
        services.AddScoped<IPredictiveAnalyticsService, PredictiveAnalyticsService>();
        services.AddScoped<IHRService, HRService>();
        services.AddSingleton<IFileStorageService, LocalFileStorageService>();

        services.AddHealthChecks()
            .AddCheck<HospitalDatabaseHealthCheck>("postgres", tags: ["ready"]);

        return services;
    }

    private sealed class HospitalDatabaseHealthCheck(IServiceScopeFactory scopeFactory) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context,
            CancellationToken cancellationToken = default)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
            var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
            return canConnect
                ? HealthCheckResult.Healthy("PostgreSQL connection is available.")
                : HealthCheckResult.Unhealthy("PostgreSQL connection is unavailable.");
        }
    }
}
