using HospitalMS.Business.Models;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

public sealed class InsuranceService(HospitalDbContext dbContext) : IInsuranceService
{
    // ── Providers ────────────────────────────────────────────────────────────

    public async Task<IReadOnlyList<InsuranceProviderResponse>> GetAllProvidersAsync(bool? activeOnly = null, CancellationToken cancellationToken = default)
    {
        var query = dbContext.InsuranceProviders.AsNoTracking().Include(p => p.TariffSchedule).AsQueryable();
        if (activeOnly == true) query = query.Where(p => p.IsActive);
        var providers = await query.OrderBy(p => p.Name).ToListAsync(cancellationToken);
        return providers.Select(ToProviderResponse).ToArray();
    }

    public async Task<InsuranceProviderResponse?> GetProviderByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var provider = await dbContext.InsuranceProviders.AsNoTracking().Include(p => p.TariffSchedule)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        return provider is null ? null : ToProviderResponse(provider);
    }

    public async Task<InsuranceProviderResponse> CreateProviderAsync(CreateInsuranceProviderRequest request, CancellationToken cancellationToken = default)
    {
        var provider = new InsuranceProvider
        {
            Name = request.Name,
            ContactPhone = request.ContactPhone,
            ContactEmail = request.ContactEmail,
            Address = request.Address
        };
        dbContext.InsuranceProviders.Add(provider);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToProviderResponse(provider);
    }

    public async Task<InsuranceProviderResponse> ToggleProviderActiveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var provider = await dbContext.InsuranceProviders.Include(p => p.TariffSchedule).FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new KeyNotFoundException($"Insurance provider '{id}' not found.");
        provider.IsActive = !provider.IsActive;
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToProviderResponse(provider);
    }

    public async Task<InsuranceProviderResponse> SetTariffAsync(Guid providerId, Guid? tariffScheduleId, CancellationToken cancellationToken = default)
    {
        var provider = await dbContext.InsuranceProviders.FindAsync([providerId], cancellationToken)
            ?? throw new KeyNotFoundException($"Insurance provider '{providerId}' not found.");
        if (tariffScheduleId is not null && !await dbContext.TariffSchedules.AnyAsync(s => s.Id == tariffScheduleId, cancellationToken))
            throw new ArgumentException("This tariff does not exist any more.");
        provider.TariffScheduleId = tariffScheduleId;
        await dbContext.SaveChangesAsync(cancellationToken);
        return (await GetProviderByIdAsync(providerId, cancellationToken))!;
    }

    // ── Patient Insurance ────────────────────────────────────────────────────

    public async Task<IReadOnlyList<PatientInsuranceResponse>> GetPatientInsuranceAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        var records = await dbContext.PatientInsurances
            .AsNoTracking()
            .Include(pi => pi.Provider).ThenInclude(p => p.TariffSchedule)
            .Where(pi => pi.PatientId == patientId)
            .OrderByDescending(pi => pi.IsPrimary)
            .ThenBy(pi => pi.CreatedAtUtc)
            .ToListAsync(cancellationToken);
        return records.Select(ToPatientInsuranceResponse).ToArray();
    }

    public async Task<PatientInsuranceResponse> AddPatientInsuranceAsync(AddPatientInsuranceRequest request, CancellationToken cancellationToken = default)
    {
        var plan = await CheckPlanAsync(request.ProviderId, request.Plan, cancellationToken);
        var record = new PatientInsurance
        {
            Plan = plan,
            PatientId = request.PatientId,
            ProviderId = request.ProviderId,
            PolicyNumber = request.PolicyNumber,
            GroupNumber = request.GroupNumber,
            IsPrimary = request.IsPrimary,
            ExpiresAt = request.ExpiresAt
        };

        if (request.IsPrimary)
            await ClearPrimaryFlagAsync(request.PatientId, cancellationToken);

        dbContext.PatientInsurances.Add(record);
        await dbContext.SaveChangesAsync(cancellationToken);

        return ToPatientInsuranceResponse(await dbContext.PatientInsurances
            .AsNoTracking().Include(pi => pi.Provider).ThenInclude(p => p.TariffSchedule)
            .FirstAsync(pi => pi.Id == record.Id, cancellationToken));
    }

    public async Task<PatientInsuranceResponse> SetPrimaryAsync(Guid patientInsuranceId, CancellationToken cancellationToken = default)
    {
        var record = await dbContext.PatientInsurances.FindAsync([patientInsuranceId], cancellationToken)
            ?? throw new KeyNotFoundException($"Patient insurance '{patientInsuranceId}' not found.");

        await ClearPrimaryFlagAsync(record.PatientId, cancellationToken);
        record.IsPrimary = true;
        await dbContext.SaveChangesAsync(cancellationToken);

        return ToPatientInsuranceResponse(await dbContext.PatientInsurances
            .AsNoTracking().Include(pi => pi.Provider).ThenInclude(p => p.TariffSchedule)
            .FirstAsync(pi => pi.Id == patientInsuranceId, cancellationToken));
    }

    public async Task<PatientInsuranceResponse> SetPlanAsync(Guid patientInsuranceId, string? plan, CancellationToken cancellationToken = default)
    {
        var record = await dbContext.PatientInsurances.FindAsync([patientInsuranceId], cancellationToken)
            ?? throw new KeyNotFoundException($"Patient insurance '{patientInsuranceId}' not found.");
        record.Plan = await CheckPlanAsync(record.ProviderId, plan, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return (await GetPatientInsuranceAsync(record.PatientId, cancellationToken)).Single(r => r.Id == patientInsuranceId);
    }

    /// <summary>The plan as the tariff writes it. Without a tariff any name is kept.</summary>
    private async Task<string?> CheckPlanAsync(Guid providerId, string? plan, CancellationToken cancellationToken)
    {
        plan = FinanceRules.Text(plan, 50);
        if (plan is null) return null;
        var plans = await dbContext.InsuranceProviders.Where(p => p.Id == providerId && p.TariffSchedule != null)
            .Select(p => p.TariffSchedule!.Plans).FirstOrDefaultAsync(cancellationToken);
        if (plans is not { Length: > 0 }) return plan;
        return plans.FirstOrDefault(p => string.Equals(p, plan, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"The tariff of this insurer has no plan \"{plan}\". It has: {string.Join(", ", plans)}.");
    }

    public async Task DeletePatientInsuranceAsync(Guid patientInsuranceId, CancellationToken cancellationToken = default)
    {
        var record = await dbContext.PatientInsurances.FindAsync([patientInsuranceId], cancellationToken)
            ?? throw new KeyNotFoundException($"Patient insurance '{patientInsuranceId}' not found.");
        dbContext.PatientInsurances.Remove(record);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    // ── Claims ───────────────────────────────────────────────────────────────

    public async Task<IReadOnlyList<InsuranceClaimResponse>> GetClaimsForInvoiceAsync(Guid invoiceId, CancellationToken cancellationToken = default)
    {
        var claims = await dbContext.InsuranceClaims
            .AsNoTracking()
            .Include(c => c.PatientInsurance).ThenInclude(pi => pi.Provider)
            .Include(c => c.Invoice)
            .Where(c => c.InvoiceId == invoiceId)
            .OrderByDescending(c => c.SubmittedAtUtc)
            .ToListAsync(cancellationToken);
        return claims.Select(ToClaimResponse).ToArray();
    }

    public async Task<InsuranceClaimResponse> CreateClaimAsync(CreateInsuranceClaimRequest request, CancellationToken cancellationToken = default)
    {
        var invoice = await dbContext.Invoices.FindAsync([request.InvoiceId], cancellationToken)
            ?? throw new KeyNotFoundException($"Invoice '{request.InvoiceId}' not found.");

        if (invoice.Status is InvoiceStatus.Draft or InvoiceStatus.Voided)
            throw new InvalidOperationException("Claims can only be submitted for issued invoices.");

        if (string.IsNullOrWhiteSpace(request.ClaimNumber))
            throw new ArgumentException("A claim number is required.", nameof(request));

        var policy = await dbContext.PatientInsurances.FindAsync([request.PatientInsuranceId], cancellationToken)
            ?? throw new KeyNotFoundException($"Patient insurance '{request.PatientInsuranceId}' not found.");

        if (policy.PatientId != invoice.PatientId)
            throw new InvalidOperationException("The insurance policy does not belong to the invoiced patient.");

        if (!policy.IsActive)
            throw new InvalidOperationException("The insurance policy is not active.");

        var claim = new InsuranceClaim
        {
            InvoiceId = request.InvoiceId,
            PatientInsuranceId = request.PatientInsuranceId,
            ClaimNumber = request.ClaimNumber
        };
        // What is claimed stays as it was, whatever happens to tariffs, rates and prices later.
        var form = await PreviewClaimAsync(request.InvoiceId, request.PatientInsuranceId, cancellationToken);
        (claim.TariffName, claim.Plan) = (form.TariffName, form.Plan);
        claim.Lines = [.. form.Lines.Select((l, i) => new InsuranceClaimLine
        {
            Position = i + 1, TariffCode = l.TariffCode, Description = l.Description, Quantity = l.Quantity,
            Charged = l.Charged, Tariff = l.Tariff, Note = l.Note
        })];
        dbContext.InsuranceClaims.Add(claim);
        await dbContext.SaveChangesAsync(cancellationToken);

        return ToClaimResponse(await dbContext.InsuranceClaims
            .AsNoTracking()
            .Include(c => c.PatientInsurance).ThenInclude(pi => pi.Provider)
            .Include(c => c.Invoice)
            .FirstAsync(c => c.Id == claim.Id, cancellationToken));
    }

    public async Task<ClaimForm> PreviewClaimAsync(Guid invoiceId, Guid patientInsuranceId, CancellationToken cancellationToken = default)
    {
        var invoice = await FindInvoiceAsync(invoiceId, cancellationToken);
        var policy = await dbContext.PatientInsurances.AsNoTracking().Include(pi => pi.Provider).ThenInclude(p => p.TariffSchedule)
            .FirstOrDefaultAsync(pi => pi.Id == patientInsuranceId, cancellationToken)
            ?? throw new KeyNotFoundException($"Patient insurance '{patientInsuranceId}' not found.");
        if (policy.PatientId != invoice.PatientId)
            throw new InvalidOperationException("The insurance policy does not belong to the invoiced patient.");

        var schedule = policy.Provider.TariffSchedule;
        var currency = invoice.Status == InvoiceStatus.Draft ? await dbContext.GetCurrencyAsync(cancellationToken) : invoice.Profile?.Currency;
        var lines = await dbContext.CompareAsync(invoice, schedule, policy.Plan, currency, cancellationToken);
        return await ToFormAsync(null, invoice, policy, schedule?.Name, policy.Plan, lines, cancellationToken);
    }

    public async Task<ClaimForm> GetClaimFormAsync(Guid claimId, CancellationToken cancellationToken = default)
    {
        var claim = await dbContext.InsuranceClaims.AsNoTracking().Include(c => c.Lines).Include(c => c.PatientInsurance).ThenInclude(pi => pi.Provider)
            .FirstOrDefaultAsync(c => c.Id == claimId, cancellationToken) ?? throw new KeyNotFoundException($"Insurance claim '{claimId}' not found.");
        return await ToFormAsync(claim, await FindInvoiceAsync(claim.InvoiceId, cancellationToken), claim.PatientInsurance, claim.TariffName, claim.Plan,
            [.. claim.Lines.OrderBy(l => l.Position).Select(l => new ClaimLineResponse(l.TariffCode, l.Description, l.Quantity, l.Charged, l.Tariff, l.Note))], cancellationToken);
    }

    private async Task<Invoice> FindInvoiceAsync(Guid id, CancellationToken cancellationToken) =>
        await dbContext.Invoices.AsNoTracking().Include(i => i.Patient).Include(i => i.Profile).FirstOrDefaultAsync(i => i.Id == id, cancellationToken)
            ?? throw new KeyNotFoundException($"Invoice '{id}' not found.");

    private async Task<ClaimForm> ToFormAsync(InsuranceClaim? claim, Invoice invoice, PatientInsurance policy, string? tariff, string? plan,
        IReadOnlyList<ClaimLineResponse> lines, CancellationToken cancellationToken)
    {
        var doctor = await dbContext.ClinicalEncounters.Where(e => e.Id == invoice.EncounterId)
            .Select(e => e.AttendingDoctor.FirstName + " " + e.AttendingDoctor.LastName).FirstOrDefaultAsync(cancellationToken);
        return new ClaimForm(claim?.Id, claim?.ClaimNumber, claim?.Status, claim?.SubmittedAtUtc,
            invoice.Id, invoice.InvoiceNumber, invoice.Status, invoice.IssuedAtUtc ?? invoice.CreatedAtUtc,
            $"{invoice.Patient.FirstName} {invoice.Patient.LastName}", invoice.Patient.MedicalRecordNumber, invoice.Patient.DateOfBirth,
            string.IsNullOrWhiteSpace(doctor) ? null : doctor.Trim(),
            policy.Id, policy.Provider.Name, policy.PolicyNumber, policy.GroupNumber, tariff, plan,
            invoice.Status == InvoiceStatus.Draft ? null : HospitalIdentity.From(invoice.Profile), lines);
    }

    public async Task<InsuranceClaimResponse> UpdateClaimStatusAsync(Guid claimId, UpdateClaimStatusRequest request, CancellationToken cancellationToken = default)
    {
        var claim = await dbContext.InsuranceClaims.FindAsync([claimId], cancellationToken)
            ?? throw new KeyNotFoundException($"Insurance claim '{claimId}' not found.");

        if (!ClaimStatus.All.Contains(request.Status))
            throw new ArgumentException($"'{request.Status}' is not a valid claim status.", nameof(request));

        if ((request.Status is ClaimStatus.Approved or ClaimStatus.Paid) && request.ApprovedAmount is not > 0)
            throw new ArgumentException("An approved amount greater than zero is required.", nameof(request));

        if (request.Status == ClaimStatus.Rejected && string.IsNullOrWhiteSpace(request.RejectionReason))
            throw new ArgumentException("A rejection reason is required.", nameof(request));

        claim.Status = request.Status;
        claim.ApprovedAmount = request.ApprovedAmount;
        claim.RejectionReason = request.RejectionReason;

        if (request.Status is ClaimStatus.Approved or ClaimStatus.Rejected or ClaimStatus.Paid)
            claim.ResolvedAtUtc = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        return ToClaimResponse(await dbContext.InsuranceClaims
            .AsNoTracking()
            .Include(c => c.PatientInsurance).ThenInclude(pi => pi.Provider)
            .Include(c => c.Invoice)
            .FirstAsync(c => c.Id == claimId, cancellationToken));
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private async Task ClearPrimaryFlagAsync(Guid patientId, CancellationToken cancellationToken)
    {
        var existing = await dbContext.PatientInsurances
            .Where(pi => pi.PatientId == patientId && pi.IsPrimary)
            .ToListAsync(cancellationToken);
        foreach (var e in existing) e.IsPrimary = false;
    }

    private static InsuranceProviderResponse ToProviderResponse(InsuranceProvider p) =>
        new(p.Id, p.Name, p.ContactPhone, p.ContactEmail, p.Address, p.IsActive, p.CreatedAtUtc,
            p.TariffScheduleId, p.TariffSchedule?.Name, p.TariffSchedule?.Plans);

    private static PatientInsuranceResponse ToPatientInsuranceResponse(PatientInsurance pi) =>
        new(pi.Id, pi.PatientId, pi.ProviderId, pi.Provider.Name,
            pi.PolicyNumber, pi.GroupNumber, pi.IsPrimary,
            pi.ExpiresAt, pi.IsActive, pi.CreatedAtUtc, pi.Plan, pi.Provider.TariffSchedule?.Plans);

    private static InsuranceClaimResponse ToClaimResponse(InsuranceClaim c) =>
        new(c.Id, c.InvoiceId, c.Invoice.InvoiceNumber,
            c.PatientInsuranceId, c.PatientInsurance.Provider.Name,
            c.PatientInsurance.PolicyNumber,
            c.ClaimNumber, c.Status,
            c.ApprovedAmount, c.RejectionReason,
            c.SubmittedAtUtc, c.ResolvedAtUtc);
}
