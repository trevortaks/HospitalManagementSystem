using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;

namespace HospitalMS.Common.Audit;

/// <summary>
/// Turns every added, modified and deleted entity of a SaveChanges call into an audit record.
/// If the context is an <see cref="IAuditTrailStore"/>, the records are added to it before the save,
/// so they are written in the same save as the changes. Once the save succeeds they also go to
/// <see cref="IAuditLogger"/>; if it fails, the audit rows are detached again so a caller that retries
/// the save does not write them twice.
/// </summary>
/// <remarks>
/// Values of properties marked <see cref="SensitiveDataAttribute"/> (or named in
/// <see cref="SensitivePropertyNames"/>) are replaced with <see cref="SensitiveDataAttribute.RedactedValue"/>.
/// Concurrency tokens are left out: they are row bookkeeping, not data.
/// </remarks>
public sealed class AuditInterceptor(IAuditLogger auditLogger, IHttpContextAccessor? httpContextAccessor = null)
    : SaveChangesInterceptor
{
    public const string ActionCreated = "Created";
    public const string ActionUpdated = "Updated";
    public const string ActionDeleted = "Deleted";

    /// <summary>
    /// Safety net for secrets on entities that lack <see cref="SensitiveDataAttribute"/>:
    /// properties with these names are always redacted.
    /// </summary>
    public static readonly IReadOnlySet<string> SensitivePropertyNames =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "PasswordHash", "Password", "SecurityStamp", "Secret" };

    private const string DataProtectionKeyType =
        "Microsoft.AspNetCore.DataProtection.EntityFrameworkCore.DataProtectionKey";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    private sealed record PendingAudit(IReadOnlyList<AuditLog> Records, IReadOnlyList<object> StoredRows);

    private readonly ConditionalWeakTable<DbContext, PendingAudit> _pending = new();

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Capture(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Capture(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        WriteToLogAsync(eventData.Context, CancellationToken.None).GetAwaiter().GetResult();
        return base.SavedChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        await WriteToLogAsync(eventData.Context, cancellationToken);
        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        Discard(eventData.Context);
        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        Discard(eventData.Context);
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    // A lost concurrent update fails the save through this hook rather than SaveChangesFailed.
    public override InterceptionResult ThrowingConcurrencyException(
        ConcurrencyExceptionEventData eventData, InterceptionResult result)
    {
        Discard(eventData.Context);
        return base.ThrowingConcurrencyException(eventData, result);
    }

    public override ValueTask<InterceptionResult> ThrowingConcurrencyExceptionAsync(
        ConcurrencyExceptionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        Discard(eventData.Context);
        return base.ThrowingConcurrencyExceptionAsync(eventData, result, cancellationToken);
    }

    private void Capture(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        // Audit rows of an earlier save on this context that did not complete: drop them, so a caller
        // that retries the save without clearing the change tracker does not write them twice.
        Discard(context);

        context.ChangeTracker.DetectChanges();

        var (userId, username, ipAddress) = GetRequestIdentity();
        var timestamp = DateTimeOffset.UtcNow;

        var records = context.ChangeTracker
            .Entries()
            .Where(static entry => entry.Entity is not AuditLog and not INoAuditLog)
            // Data Protection key rows hold secret key material: never copy them into the audit log.
            .Where(static entry => entry.Metadata.ClrType.FullName != DataProtectionKeyType)
            .Where(static entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(entry => CreateAuditLog(entry, timestamp, userId, username, ipAddress))
            .ToArray();

        if (records.Length == 0)
        {
            return;
        }

        IReadOnlyList<object> storedRows = context is IAuditTrailStore store ? store.AddAuditRecords(records) : [];
        _pending.AddOrUpdate(context, new PendingAudit(records, storedRows));
    }

    private async Task WriteToLogAsync(DbContext? context, CancellationToken cancellationToken)
    {
        if (context is null || !_pending.TryGetValue(context, out var pending))
        {
            return;
        }

        _pending.Remove(context);
        foreach (var record in pending.Records)
        {
            await auditLogger.LogAsync(record, cancellationToken);
        }
    }

    private void Discard(DbContext? context)
    {
        if (context is null || !_pending.TryGetValue(context, out var pending))
        {
            return;
        }

        _pending.Remove(context);
        foreach (var row in pending.StoredRows)
        {
            var entry = context.Entry(row);
            if (entry.State == EntityState.Added)
            {
                entry.State = EntityState.Detached;
            }
        }
    }

    private (string? UserId, string? Username, string? IpAddress) GetRequestIdentity()
    {
        var httpContext = httpContextAccessor?.HttpContext;
        if (httpContext is null)
        {
            return (null, null, null);
        }

        var user = httpContext.User;
        var isAuthenticated = user.Identity?.IsAuthenticated == true;
        return (
            isAuthenticated ? user.FindFirstValue(ClaimTypes.NameIdentifier) : null,
            isAuthenticated ? user.FindFirstValue(ClaimTypes.Name) ?? user.Identity?.Name : null,
            httpContext.Connection.RemoteIpAddress?.ToString());
    }

    private static AuditLog CreateAuditLog(
        EntityEntry entry, DateTimeOffset timestamp, string? userId, string? username, string? ipAddress)
    {
        var changes = GetChanges(entry);

        return new AuditLog
        {
            Action = entry.State switch
            {
                EntityState.Added => ActionCreated,
                EntityState.Deleted => ActionDeleted,
                _ => ActionUpdated
            },
            Resource = entry.Metadata.ClrType.Name,
            EntityId = GetEntityId(entry),
            Details = JsonSerializer.Serialize(changes, JsonOptions),
            ChangedProperties = changes.Keys.ToArray(),
            Timestamp = timestamp,
            UserId = userId,
            Username = username,
            IpAddress = ipAddress
        };
    }

    public static bool IsSensitive(IPropertyBase property) =>
        SensitivePropertyNames.Contains(property.Name)
        || property.PropertyInfo?.GetCustomAttribute<SensitiveDataAttribute>(inherit: true) is not null;

    private static string? GetEntityId(EntityEntry entry)
    {
        var key = entry.Metadata.FindPrimaryKey();
        if (key is not { Properties.Count: 1 })
        {
            return null;
        }

        var property = entry.Property(key.Properties[0].Name);
        var value = entry.State == EntityState.Added ? property.CurrentValue : property.OriginalValue;
        return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static Dictionary<string, object?> GetChanges(EntityEntry entry)
    {
        var changes = new Dictionary<string, object?>();

        foreach (var property in entry.Properties)
        {
            var metadata = property.Metadata;
            if (metadata.IsConcurrencyToken)
            {
                continue;
            }

            var sensitive = IsSensitive(metadata);
            switch (entry.State)
            {
                case EntityState.Added:
                    changes[metadata.Name] = sensitive ? SensitiveDataAttribute.RedactedValue : property.CurrentValue;
                    break;
                case EntityState.Deleted:
                    changes[metadata.Name] = sensitive ? SensitiveDataAttribute.RedactedValue : property.OriginalValue;
                    break;
                case EntityState.Modified when property.IsModified && !Equals(property.OriginalValue, property.CurrentValue):
                    changes[metadata.Name] = sensitive
                        ? new { From = SensitiveDataAttribute.RedactedValue, To = SensitiveDataAttribute.RedactedValue }
                        : new { From = property.OriginalValue, To = property.CurrentValue };
                    break;
            }
        }

        return changes;
    }
}
