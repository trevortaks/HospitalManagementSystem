namespace HospitalMS.Common.Audit;

/// <summary>
/// Implemented by a DbContext that keeps its own audit table. <see cref="AuditInterceptor"/> hands it
/// the audit records of a SaveChanges call before the save runs, so the store can add its audit rows
/// to the same save (and the same transaction) as the changes they describe.
/// </summary>
public interface IAuditTrailStore
{
    /// <summary>Adds one tracked audit row per record and returns the row entities it added.</summary>
    IReadOnlyList<object> AddAuditRecords(IReadOnlyList<AuditLog> records);
}
