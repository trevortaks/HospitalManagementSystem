using System.Security.Cryptography;
using HospitalMS.Business;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;

namespace HospitalMS.Web.Infrastructure;

/// <summary>
/// Where sessions are kept. <c>Sessions:Store=Memory</c> (the default) ends them when the web app restarts, as always.
/// <c>Database</c> keeps them, which also needs <c>Sessions:KeysPath</c>: a folder that outlives the container, for the keys
/// that protect cookies and forms and encrypt the stored sessions.
/// </summary>
public static class SessionStore
{
    public const string StoreSetting = "Sessions:Store", KeysPathSetting = "Sessions:KeysPath";

    public static void AddSessionStore(this WebApplicationBuilder builder)
    {
        var store = builder.Configuration[StoreSetting]?.Trim();
        if (string.IsNullOrEmpty(store) || store.Equals("Memory", StringComparison.OrdinalIgnoreCase))
        {
            builder.Services.AddDistributedMemoryCache();
            return;
        }
        if (!store.Equals("Database", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"The setting {StoreSetting} must be Memory or Database.");

        var path = builder.Configuration[KeysPathSetting];
        if (string.IsNullOrWhiteSpace(path)) throw new InvalidOperationException($"{StoreSetting}=Database needs {KeysPathSetting}.");
        // Keys that cannot be written would sign everyone out at each restart without a word, so this stops the start instead.
        var folder = OperatingSystem.IsWindows() ? Directory.CreateDirectory(path)
            : Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var probe = Path.Combine(folder.FullName, $".probe-{Guid.NewGuid():N}");
        File.WriteAllText(probe, "");
        File.Delete(probe);

        builder.Services.AddDataProtection().SetApplicationName("HospitalMS.Web").PersistKeysToFileSystem(folder);
        builder.Services.AddSingleton<IDistributedCache, DatabaseSessionCache>();
    }
}

/// <summary>
/// Sessions in the <see cref="WebSession"/> table. A session holds the person's sign-in token, so it is encrypted, and the table
/// does not show the key by which the browser finds it: reading the database, or a backup, is not enough to take a session over.
/// </summary>
public sealed class DatabaseSessionCache(IServiceScopeFactory scopes, IDataProtectionProvider protection) : IDistributedCache
{
    // Every page would otherwise write a new end time.
    private static readonly TimeSpan RefreshStep = TimeSpan.FromMinutes(1), CleanupInterval = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan DefaultIdle = TimeSpan.FromMinutes(20);

    private readonly IDataProtector _protector = protection.CreateProtector("HospitalMS.Web.Sessions");
    private long _nextCleanup;

    public async Task<byte[]?> GetAsync(string key, CancellationToken token = default)
    {
        var id = OneTimeSecret.Hash(key);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
        var now = DateTime.UtcNow;
        var row = await db.WebSessions.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id && s.ExpiresAtUtc > now, token);
        if (row is null) return null;
        await ExtendAsync(db, row, now, token);
        try { return Open(row); }
        catch (CryptographicException) { return null; } // the keys were replaced: the person signs in again
    }

    public async Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
    {
        var id = OneTimeSecret.Hash(key);
        var now = DateTime.UtcNow;
        var idle = options.SlidingExpiration ?? options.AbsoluteExpirationRelativeToNow ?? DefaultIdle;
        var sealedValue = _protector.Protect([.. Convert.FromHexString(id), .. value]);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
        var ends = now + idle;
        var seconds = (int)idle.TotalSeconds;
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "WebSessions" ("Id", "Value", "ExpiresAtUtc", "IdleSeconds") VALUES ({id}, {sealedValue}, {ends}, {seconds})
            ON CONFLICT ("Id") DO UPDATE SET "Value" = EXCLUDED."Value", "ExpiresAtUtc" = EXCLUDED."ExpiresAtUtc", "IdleSeconds" = EXCLUDED."IdleSeconds"
            """, token);

        var due = Interlocked.Read(ref _nextCleanup);
        if (now.Ticks > due && Interlocked.CompareExchange(ref _nextCleanup, now.Add(CleanupInterval).Ticks, due) == due)
            await db.WebSessions.Where(s => s.ExpiresAtUtc <= now).ExecuteDeleteAsync(token);
    }

    public async Task RefreshAsync(string key, CancellationToken token = default)
    {
        var id = OneTimeSecret.Hash(key);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
        var now = DateTime.UtcNow;
        if (await db.WebSessions.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id && s.ExpiresAtUtc > now, token) is { } row)
            await ExtendAsync(db, row, now, token);
    }

    public async Task RemoveAsync(string key, CancellationToken token = default)
    {
        var id = OneTimeSecret.Hash(key);
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<HospitalDbContext>().WebSessions.Where(s => s.Id == id).ExecuteDeleteAsync(token);
    }

    // The interface has these too. Sessions are loaded synchronously when nobody loaded them before.
    public byte[]? Get(string key) => GetAsync(key).GetAwaiter().GetResult();
    public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => SetAsync(key, value, options).GetAwaiter().GetResult();
    public void Refresh(string key) => RefreshAsync(key).GetAwaiter().GetResult();
    public void Remove(string key) => RemoveAsync(key).GetAwaiter().GetResult();

    /// <summary>The content starts with the row's own id, so that content moved to another row is not accepted.</summary>
    private byte[]? Open(WebSession row)
    {
        var content = _protector.Unprotect(row.Value);
        var id = Convert.FromHexString(row.Id);
        return content.AsSpan().StartsWith(id) ? content[id.Length..] : null;
    }

    private static async Task ExtendAsync(HospitalDbContext db, WebSession row, DateTime now, CancellationToken token)
    {
        var ends = now.AddSeconds(row.IdleSeconds);
        if (ends - row.ExpiresAtUtc < RefreshStep) return;
        await db.WebSessions.Where(s => s.Id == row.Id && s.ExpiresAtUtc < ends).ExecuteUpdateAsync(s => s.SetProperty(x => x.ExpiresAtUtc, ends), token);
    }
}
