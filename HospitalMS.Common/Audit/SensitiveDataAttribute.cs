namespace HospitalMS.Common.Audit;

/// <summary>
/// Marks an entity property whose value must never leave the database through the audit trail:
/// <see cref="AuditInterceptor"/> records that it changed but writes <see cref="RedactedValue"/>
/// in place of its old and new values, both in stored audit entries and in the application log.
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
public sealed class SensitiveDataAttribute : Attribute
{
    public const string RedactedValue = "***";
}
