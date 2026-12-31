using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace HospitalMS.Business.Services;

/// <summary>Numbers for new patients: the hospital's prefix and the next number of a sequence, such as MRN-000123.</summary>
public static class PatientNumbers
{
    public const string DefaultPrefix = "MRN-";
    public const int MaxPrefixLength = 10;

    public static string Format(string prefix, long number) => $"{prefix}{number:000000}";

    public static async Task<string> GetPatientNumberPrefixAsync(this HospitalDbContext dbContext, CancellationToken cancellationToken) =>
        await dbContext.HospitalSettings.AsNoTracking().Where(s => s.Key == HospitalSetting.PatientNumberPrefix)
            .Select(s => s.Value).FirstOrDefaultAsync(cancellationToken) ?? DefaultPrefix;

    /// <summary>
    /// The database never gives the same number twice, not even to two requests at the same moment or after a patient
    /// is deleted. Numbers that someone typed in earlier are skipped.
    /// </summary>
    public static async Task<string> NextPatientNumberAsync(this HospitalDbContext dbContext, CancellationToken cancellationToken)
    {
        var prefix = await dbContext.GetPatientNumberPrefixAsync(cancellationToken);
        // Only the tests use a database without sequences.
        var fallback = dbContext.Database.IsRelational() ? 0 : await dbContext.Patients.LongCountAsync(cancellationToken);
        while (true)
        {
            var next = dbContext.Database.IsRelational()
                ? (await dbContext.Database.SqlQueryRaw<long>($"""SELECT nextval('"{HospitalDbContext.PatientNumberSequence}"') AS "Value" """).ToListAsync(cancellationToken))[0]
                : ++fallback;
            var number = Format(prefix, next);
            var lower = number.ToLowerInvariant();
            if (!await dbContext.Patients.AnyAsync(p => p.MedicalRecordNumber == number || p.MedicalRecordNumber == lower, cancellationToken))
                return number;
        }
    }
}
