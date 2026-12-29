using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MimeKit;
using OtpNet;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>Accounts through the pages: administration, forgotten passwords, confirmed addresses, codes and sessions. Emails become files.</summary>
public sealed class AccountWorkflowTests : WebWorkflow
{
    private const string NewPassword = "another-long-password";
    private readonly DirectoryInfo _mail = Directory.CreateTempSubdirectory("hms-mail-");
    private readonly DirectoryInfo _keys = Directory.CreateTempSubdirectory("hms-keys-");
    private readonly LogCollector _log = new();

    protected override void ConfigureApi(IWebHostBuilder host)
    {
        host.UseSetting("RateLimiting:SignInsPerMinutePerUsername", "100"); // SignInRateLimitTests are about this one
        host.UseSetting("Email:Provider", "Folder");
        host.UseSetting("Email:Folder", _mail.FullName);
        host.UseSetting("Email:From", "no-reply@hospital.example");
        host.UseSetting("Accounts:SiteUrl", "https://hospital.example");
        host.UseSetting("Accounts:EmailVerification", "Required");
        host.UseSetting("Accounts:MfaKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        host.ConfigureTestServices(services => services.AddSingleton<ILoggerProvider>(_log));
    }

    protected override void ConfigureWeb(IWebHostBuilder host)
    {
        host.UseSetting("Sessions:Store", "Database");
        host.UseSetting("Sessions:KeysPath", _keys.FullName);
        host.ConfigureTestServices(services => services.AddSingleton<ILoggerProvider>(_log));
    }

    public override async Task DisposeAsync()
    {
        await base.DisposeAsync();
        _mail.Delete(recursive: true);
        _keys.Delete(recursive: true);
    }

    /// <summary>The nth email to an address, and the secret of the link in it.</summary>
    private async Task<(string Text, string Secret)> MailAsync(string to, int number = 1)
    {
        for (var i = 0; i < 100; i++)
        {
            var mails = Mails().Where(m => m.To.ToString() == to).ToArray();
            if (mails.Length >= number)
            {
                var text = mails[number - 1].TextBody ?? "";
                return (text, Regex.Match(text, "https://hospital\\.example/auth/[a-z-]+#(\\S+)").Groups[1].Value);
            }
            await Task.Delay(100);
        }
        throw new TimeoutException($"There is no email {number} to {to}.");
    }

    private IEnumerable<MimeMessage> Mails()
    {
        foreach (var file in _mail.GetFiles("*.eml").OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            MimeMessage message;
            try { message = MimeMessage.Load(file.FullName); }
            catch (Exception ex) when (ex is FormatException or IOException) { continue; } // still being written
            if (message.TextBody is not null) yield return message;
        }
    }

    private static Task<string> ResetAsync(PageBrowser browser, string secret, string password = NewPassword, string? repeat = null) =>
        browser.SubmitAsync("/auth/reset-password", "/auth/reset-password", ("Token", secret), ("Password", password), ("repeat", repeat ?? password));

    private async Task<User> ReadAsync(Guid id)
    {
        await using var context = CreateContext();
        return await context.Users.AsNoTracking().SingleAsync(u => u.Id == id);
    }

    private const string SignedOut = "Enter your details to open your dashboard";

    [PostgresFact]
    public async Task AnAdmin_FindsAndLooksAfterAccounts()
    {
        await AddStaffAsync("boss", UserRoles.Admin);
        var nurse = await AddStaffAsync("sister", UserRoles.Nurse);
        var (_, patient) = await AddPatientAccountAsync("jane", "Jane");
        var boss = await SignInAsync("boss");
        var sister = await SignInAsync("sister");
        var page = $"/users/{nurse.Id}";

        var list = await boss.OpenAsync("/users?role=Nurse&active=true");
        Assert.Contains("/users/" + nurse.Id, list);
        Assert.DoesNotContain("class=\"pt-fullname\">boss<", list);
        Assert.Contains("Connected", await boss.OpenAsync("/users?text=JANE"));
        Assert.Contains("No accounts match", await boss.OpenAsync("/users?active=false"));

        var details = await boss.SubmitAsync($"{page}/edit", $"{page}/edit", ("FirstName", "Rudo"), ("LastName", "Dube"), ("Role", "Admin"), ("IsActive", "false"));
        Assert.Contains("Rudo Dube", details);
        Assert.Contains("Logged in", details); // her history
        Assert.Contains("must be a string with a maximum length", await boss.SubmitAsync($"{page}/edit", $"{page}/edit", ("PhoneNumber", new string('1', 21))));
        var stored = await ReadAsync(nurse.Id);
        Assert.Equal((UserRoles.Nurse, true), (stored.Role, stored.IsActive)); // extra fields change nothing

        // Creating leads to the new account; a role that does not exist is refused.
        (string, string)[] account = [("Username", "dr.new"), ("Email", "new@staff.example"), ("Password", Password)];
        Assert.Contains("is not a valid role", await boss.SubmitAsync("/auth/register", "/auth/register", [.. account, ("Role", "Owner")]));
        Assert.Contains("dr.new", await boss.SubmitAsync("/auth/register", "/auth/register", [.. account, ("Role", "Doctor")]));

        // Deactivating ends the open session at once, and activating does not bring it back.
        Assert.Contains("deactivated", await boss.SubmitAsync(page, $"{page}/active", ("active", "false")));
        Assert.Contains(SignedOut, await sister.OpenAsync("/account"));
        await boss.SubmitAsync(page, $"{page}/active", ("active", "true"));
        Assert.Contains(SignedOut, await sister.OpenAsync("/account"));
        sister = await SignInAsync("sister");
        await boss.SubmitAsync(page, $"{page}/end-sessions");
        Assert.Contains(SignedOut, await sister.OpenAsync("/account"));

        // Nobody else gets in, and the last Admin stays.
        sister = await SignInAsync("sister");
        foreach (var other in new[] { sister, patient }) Assert.Equal(HttpStatusCode.Forbidden, await other.StatusAsync("/users"));
        Assert.Equal(HttpStatusCode.Forbidden, await sister.StatusAsync(page));
        Guid bossId;
        await using (var context = CreateContext()) bossId = (await context.Users.SingleAsync(u => u.Username == "boss")).Id;
        Assert.Contains("the only active administrator", await boss.SubmitAsync($"/users/{bossId}", $"/users/{bossId}/active", ("active", "false")));
    }

    [PostgresFact]
    public async Task TwoAdmins_CannotRemoveEachOther()
    {
        for (var round = 0; round < 5; round++)
        {
            User a = await AddStaffAsync($"a{round}", UserRoles.Admin), b = await AddStaffAsync($"b{round}", UserRoles.Admin);
            var results = await Task.WhenAll(new[] { a, b }.Select(u => Task.Run(async () =>
            {
                try { await Service<IUserService>().SetActiveAsync(u.Id, false); return true; }
                catch (InvalidOperationException) { return false; }
            })));
            Assert.Single(results, r => r);
            await using var context = CreateContext();
            await context.Users.ExecuteDeleteAsync();
        }
    }

    [PostgresFact]
    public async Task AForgottenPassword_IsReplaced_ByALinkThatWorksOnce()
    {
        var user = await AddStaffAsync("sister", UserRoles.Nurse);
        var open = await SignInAsync("sister");
        var visitor = Browser();
        Task<string> Forgot(string account) => visitor.SubmitAsync("/auth/forgot-password", "/auth/forgot-password", ("account", account));
        static string Shown(string page) => Regex.Replace(page, "value=\"[^\"]*\"", "");

        var unknown = await Forgot("nobody@nowhere.example");
        var known = await Forgot($" {user.Email.ToUpperInvariant()} ");
        Assert.Contains("If there is an account", unknown);
        Assert.Equal(Shown(unknown), Shown(known));
        var (text, secret) = await MailAsync(user.Email);
        Assert.Contains("'sister'", text);
        Assert.Single(Mails());

        // Mistakes do not use the link up.
        Assert.Contains("at least 10 characters", await ResetAsync(visitor, secret, "short"));
        Assert.Contains("not the same", await ResetAsync(visitor, secret, repeat: "something-else"));
        Assert.Contains("expired or was already used", await ResetAsync(visitor, secret + "x"));
        Assert.Contains("Present password", await open.OpenAsync("/account")); // still signed in
        Assert.Contains("Your new password is saved", await ResetAsync(visitor, secret));
        Assert.Contains("expired or was already used", await ResetAsync(visitor, secret, "yet-another-password"));

        Assert.Contains(SignedOut, await open.OpenAsync("/account"));
        Assert.Contains("Invalid username or password", await visitor.SubmitAsync("/auth/login", "/auth/login", ("Username", "sister"), ("Password", Password)));
        await SignInAsync("sister", NewPassword);
        Assert.Contains("was changed", (await MailAsync(user.Email, 2)).Text);
        Assert.NotNull((await ReadAsync(user.Id)).EmailVerifiedAtUtc); // the link came from that mailbox

        // Expired links and those to an earlier address are refused.
        await Forgot("sister");
        var (_, late) = await MailAsync(user.Email, 3);
        await using (var context = CreateContext())
            await context.AccountTokens.Where(t => t.UsedAtUtc == null).ExecuteUpdateAsync(t => t.SetProperty(x => x.ExpiresAtUtc, DateTime.UtcNow.AddSeconds(-1)));
        Assert.Contains("expired or was already used", await ResetAsync(visitor, late));

        // Three an hour, whoever asks.
        await Forgot("sister");
        var (_, third) = await MailAsync(user.Email, 4);
        await Forgot("sister");
        await Forgot("nobody"); // the queue is worked off in order, so the one before is done first
        await Task.Delay(500);
        Assert.Equal(4, Mails().Count());
        await using (var context = CreateContext()) await context.Users.ExecuteUpdateAsync(u => u.SetProperty(x => x.Email, "moved@staff.example"));
        Assert.Contains("expired or was already used", await ResetAsync(visitor, third));

        // Nothing secret is stored or logged.
        await using (var context = CreateContext())
        {
            var history = await context.AuditEntries.Where(a => a.EntityId == user.Id).ToListAsync();
            Assert.Contains(history, a => a.Action == AuditAction.PasswordReset);
            Assert.Contains(history, a => a.Action == AuditAction.PasswordResetRequested && a.PerformedByUserId == null);
            var kept = string.Join('\n', history.Select(a => a.Details)) + string.Join('\n', await context.AccountTokens.Select(t => t.TokenHash).ToListAsync()) + _log.Text;
            foreach (var hidden in new[] { secret, late, third, NewPassword, Password }) Assert.DoesNotContain(hidden, kept);
        }
    }

    [PostgresFact]
    public async Task ALink_UsedTwiceAtOnce_WorksOnce()
    {
        var user = await AddStaffAsync("sister", UserRoles.Nurse);
        var link = await Service<IAccountRecoveryService>().CreateResetAsync(user.Id, sendEmail: false, (null, "test"));
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(async () =>
        {
            try { await Service<IAccountRecoveryService>().ResetPasswordAsync(new(link.Token!, $"password-number-{i}")); return i; }
            catch (ArgumentException) { return -1; }
        })));
        var winner = Assert.Single(results, r => r >= 0);
        await SignInAsync("sister", $"password-number-{winner}");
    }

    [PostgresFact]
    public async Task AnAdmin_HandsALinkOver_OrSendsIt()
    {
        await AddStaffAsync("boss", UserRoles.Admin);
        var user = await AddStaffAsync("sister", UserRoles.Nurse);
        var boss = await SignInAsync("boss");
        var page = $"/users/{user.Id}";

        Assert.Contains("The link is sent", await boss.SubmitAsync(page, $"{page}/reset-password", ("sendEmail", "true")));
        await MailAsync(user.Email);

        var shown = await boss.SubmitAsync(page, $"{page}/reset-password", ("sendEmail", "false"));
        var secret = Regex.Match(shown, "/auth/reset-password#([\\w-]+)").Groups[1].Value;
        Assert.NotEmpty(secret);
        Assert.DoesNotContain(secret, await boss.OpenAsync(page)); // only once
        Assert.Contains("Password reset requested", await boss.OpenAsync(page));
        Assert.Contains("Your new password is saved", await ResetAsync(Browser(), secret));
        Assert.Null((await ReadAsync(user.Id)).EmailVerifiedAtUtc); // says nothing about the mailbox

        await boss.SubmitAsync(page, $"{page}/active", ("active", "false"));
        Assert.Contains("not active", await boss.SubmitAsync(page, $"{page}/reset-password", ("sendEmail", "false")));
        Assert.DoesNotContain(secret, _log.Text);
    }

    [PostgresFact]
    public async Task ANewPatient_ConfirmsTheAddress_BeforeAskingForARecord_ButNobodyIsLockedOut()
    {
        // An account from before the setting, connected to its record: nothing changes for it.
        var (_, before) = await AddPatientAccountAsync("jane", "Jane");
        Assert.Contains("Jane", await before.OpenAsync("/portal"));

        var visitor = Browser();
        await visitor.SubmitAsync("/auth/sign-up", "/auth/sign-up", ("Username", "newbie"), ("Email", "newbie@patients.example"), ("Password", Password));
        Task<string> Ask() => visitor.SubmitAsync("/portal/link", "/portal/link",
            ("Form.FirstName", "New"), ("Form.LastName", "Person"), ("Form.DateOfBirth", "1990-01-01"), ("Form.PhoneNumber", "077"));
        Assert.Contains("Confirm your email address first", await Ask());
        Assert.Contains("Confirm this address", await visitor.OpenAsync("/account"));

        var (_, secret) = await MailAsync("newbie@patients.example");
        await visitor.OpenAsync("/auth/verify-email"); // opening the page alone confirms nothing
        Assert.Contains("Confirm your email address first", await Ask());
        Assert.Contains("is confirmed", await visitor.SubmitAsync("/auth/verify-email", "/auth/verify-email", ("Token", secret)));
        Assert.Contains("We are checking your details", await Ask());

        await AddStaffAsync("boss", UserRoles.Admin);
        var boss = await SignInAsync("boss");
        Assert.Contains("Asked for", await boss.OpenAsync("/users?text=newbie"));

        // Another address has to be confirmed again.
        Guid id;
        await using (var context = CreateContext()) id = (await context.Users.SingleAsync(u => u.Username == "newbie")).Id;
        Assert.Contains("not confirmed", await boss.SubmitAsync($"/users/{id}", $"/users/{id}/email", ("email", "other@patients.example")));
        await MailAsync("other@patients.example");
        Assert.Contains("Enter a valid email", await boss.SubmitAsync($"/users/{id}", $"/users/{id}/email", ("email", "nonsense")));
    }

    private static string AppCode(string key, int stepsAhead = 0) =>
        new Totp(Base32Encoding.ToBytes(key)).ComputeTotp(DateTime.UtcNow.AddSeconds(30 * stepsAhead));

    private async Task<(string Key, string[] RecoveryCodes, string Used)> SetUpAppAsync(PageBrowser browser)
    {
        var setup = await browser.SubmitAsync("/account", "/account/authenticator/start", ("password", Password));
        var key = Regex.Match(setup, "name=\"secret\" value=\"([A-Z2-7 ]+)\"").Groups[1].Value.Replace(" ", "");
        var uri = Regex.Match(setup, "name=\"uri\" value=\"([^\"]+)\"").Groups[1].Value;
        Assert.Contains("<svg", setup);
        Assert.StartsWith("otpauth://totp/", uri);
        Assert.Contains("code is not right", await browser.SubmitAsync("/account", "/account/authenticator/confirm", ("code", "abc"), ("secret", key), ("uri", uri)));
        var used = AppCode(key);
        var codes = await browser.SubmitAsync("/account", "/account/authenticator/confirm", ("code", used));
        return (key, [.. Regex.Matches(codes, "<li>([A-Z2-7-]{19})</li>").Select(m => m.Groups[1].Value)], used);
    }

    private async Task<(PageBrowser Browser, string Page)> SignInWithCodeAsync(string username, string code)
    {
        var browser = await SignInAsync(username);
        return (browser, await browser.SubmitAsync("/auth/code", "/auth/code", ("code", code)));
    }

    [PostgresFact]
    public async Task AnAuthenticatorApp_IsNeeded_OnceItIsSetUp()
    {
        await AddStaffAsync("boss", UserRoles.Admin);
        var user = await AddStaffAsync("sister", UserRoles.Nurse);
        var elsewhere = await SignInAsync("sister");
        var sister = await SignInAsync("sister");
        Assert.Contains("Your password is not right", await sister.SubmitAsync("/account", "/account/authenticator/start", ("password", "wrong-password")));
        var (key, codes, used) = await SetUpAppAsync(sister);
        Assert.Equal(10, codes.Distinct().Count());
        Assert.Contains("10</strong> unused recovery codes", await sister.OpenAsync("/account")); // this browser stays signed in
        Assert.Contains(SignedOut, await elsewhere.OpenAsync("/account"));

        // The password alone opens nothing.
        var half = await SignInAsync("sister");
        Assert.Contains(SignedOut, await half.OpenAsync("/account"));

        // The code that set it up does not work again; the next one does, once.
        var next = AppCode(key, 1);
        Assert.Contains("code is not right", (await SignInWithCodeAsync("sister", used)).Page);
        var (signedIn, _) = await SignInWithCodeAsync("sister", next);
        Assert.Contains("My account", await signedIn.OpenAsync("/account"));
        Assert.Contains("code is not right", (await SignInWithCodeAsync("sister", next)).Page);

        // A recovery code works once, however it is typed.
        var (recovered, _) = await SignInWithCodeAsync("sister", codes[0].ToLowerInvariant().Replace('-', ' '));
        Assert.Contains("9</strong> unused recovery codes", await recovered.OpenAsync("/account"));
        Assert.Contains("code is not right", (await SignInWithCodeAsync("sister", codes[0])).Page);

        // New codes replace the old ones. Both proofs are needed, for this and for switching off.
        Assert.Contains("password is not right", await recovered.SubmitAsync("/account", "/account/authenticator/recovery-codes", ("password", "wrong-password"), ("code", codes[1])));
        Assert.Contains("code is not right", await recovered.SubmitAsync("/account", "/account/authenticator/disable", ("password", Password), ("code", "000")));
        var fresh = await recovered.SubmitAsync("/account", "/account/authenticator/recovery-codes", ("password", Password), ("code", codes[1]));
        Assert.DoesNotContain(codes[2], fresh);
        Assert.Contains("code is not right", (await SignInWithCodeAsync("sister", codes[2])).Page);

        // The phone and the codes are lost: an Admin removes the app, and that ends the sessions.
        var boss = await SignInAsync("boss");
        Assert.Contains("authenticator app is removed", await boss.SubmitAsync($"/users/{user.Id}", $"/users/{user.Id}/reset-second-factor"));
        Assert.Contains(SignedOut, await recovered.OpenAsync("/account"));
        Assert.Contains("Present password", await (await SignInAsync("sister")).OpenAsync("/account")); // without a code
        await using var context = CreateContext();
        Assert.False(await context.UserAuthenticators.AnyAsync());
        var history = await context.AuditEntries.Where(a => a.EntityId == user.Id).ToListAsync();
        foreach (var action in new[] { AuditAction.SecondFactorEnabled, AuditAction.SecondFactorFailed, AuditAction.RecoveryCodeUsed, AuditAction.RecoveryCodesReplaced })
            Assert.Contains(history, a => a.Action == action && a.PerformedByUsername == "sister");
        Assert.Contains(history, a => a.Action == AuditAction.SecondFactorReset && a.PerformedByUsername == "boss");
        var kept = string.Join('\n', history.Select(a => a.Details)) + _log.Text;
        foreach (var hidden in codes.Append(key)) Assert.DoesNotContain(hidden, kept);
    }

    [PostgresFact]
    public async Task WrongCodes_AreLimited_AndPatientsAreNotAsked()
    {
        var user = await AddStaffAsync("sister", UserRoles.Nurse);
        var (key, codes, _) = await SetUpAppAsync(await SignInAsync("sister"));
        await using (var context = CreateContext())
        {
            Assert.DoesNotContain(key, (await context.UserAuthenticators.SingleAsync()).Secret);
            Assert.DoesNotContain(codes[0].Replace("-", ""), string.Join(' ', await context.AccountTokens.Select(t => t.TokenHash).ToListAsync()));
        }

        // Straight at the service: the limit per minute of the API would hide this one.
        for (var round = 0; round < 2; round++)
        {
            var step = (await Service<IUserService>().LoginAsync(new("sister", Password))).SecondFactorToken!;
            for (var i = 0; i < 5; i++) await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Service<ISecondFactorService>().SignInAsync(new(step, "000000x")));
            await Assert.ThrowsAsync<TimeoutException>(() => Service<ISecondFactorService>().SignInAsync(new(step, codes[0])));
        }
        var again = (await Service<IUserService>().LoginAsync(new("sister", Password))).SecondFactorToken!;
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service<ISecondFactorService>().SignInAsync(new(again, codes[0]))); // the right one, too late
        await using (var context = CreateContext())
            await context.AccountTokens.Where(t => t.FailedAttempts > 0).ExecuteUpdateAsync(t => t.SetProperty(x => x.CreatedAtUtc, DateTime.UtcNow.AddHours(-2)));

        // One code sent several times at once signs in once.
        var steps = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ => (await Service<IUserService>().LoginAsync(new("sister", Password))).SecondFactorToken!));
        var results = await Task.WhenAll(steps.Select(s => Task.Run(async () =>
        {
            try { return (await Service<ISecondFactorService>().SignInAsync(new(s, codes[0]))).UserId == user.Id; }
            catch (UnauthorizedAccessException) { return false; }
        })));
        Assert.Single(results, r => r);

        var (_, patient) = await AddPatientAccountAsync("jane", "Jane");
        Assert.DoesNotContain("Authenticator app", await patient.OpenAsync("/account"));
        Assert.Contains("not available", await patient.SubmitAsync("/account", "/account/authenticator/start", ("password", Password)));
    }

    [PostgresFact]
    public async Task ChangingThePassword_KeepsThisBrowser_AndEndsTheOthers()
    {
        await AddStaffAsync("sister", UserRoles.Nurse);
        PageBrowser here = await SignInAsync("sister"), there = await SignInAsync("sister");
        Task<string> Change(string current, string wanted) =>
            here.SubmitAsync("/account", "/account/password", ("currentPassword", current), ("newPassword", wanted), ("repeat", wanted));

        Assert.Contains("present password is not right", await Change("wrong-password", NewPassword));
        Assert.Contains("must not contain the username", await Change(Password, "sister-sister-1"));
        Assert.Contains("Your password is changed", await Change(Password, NewPassword));
        Assert.Contains("My account", await here.OpenAsync("/account"));
        Assert.Contains(SignedOut, await there.OpenAsync("/account"));
        await SignInAsync("sister", NewPassword);
    }

    [PostgresFact]
    public async Task Sessions_SurviveARestart_WithoutBeingReadableInTheDatabase()
    {
        var user = await AddStaffAsync("sister", UserRoles.Nurse);
        var cookies = new CookieContainer();
        await SignInAsync("sister", browser: Browser(cookies));
        await using (var context = CreateContext())
        {
            var row = Assert.Single(await context.WebSessions.ToListAsync());
            var content = System.Text.Encoding.Latin1.GetString(row.Value);
            Assert.DoesNotContain("eyJ", content); // how every token starts
            Assert.DoesNotContain("sister", content);
            Assert.InRange(row.ExpiresAtUtc, DateTime.UtcNow.AddMinutes(58), DateTime.UtcNow.AddMinutes(61));
        }
        Assert.All(cookies.GetAllCookies().Where(c => c.Name.Contains("Session")), c => Assert.True(c is { HttpOnly: true, Secure: true }));

        await RestartWebAsync();
        var browser = Browser(cookies);
        Assert.Contains("My account", await browser.OpenAsync("/account"));
        await browser.SubmitAsync("/account", "/account/password", ("currentPassword", "wrong"), ("newPassword", "x"), ("repeat", "x")); // forms work too

        // Ended by an Admin, by time, or by lost keys: the stored session opens nothing.
        await Service<IUserService>().SetActiveAsync(user.Id, false);
        Assert.Contains(SignedOut, await browser.OpenAsync("/account"));
        await Service<IUserService>().SetActiveAsync(user.Id, true);
        await SignInAsync("sister", browser: browser);
        await using (var context = CreateContext()) await context.WebSessions.ExecuteUpdateAsync(s => s.SetProperty(x => x.ExpiresAtUtc, DateTime.UtcNow.AddSeconds(-1)));
        Assert.Contains(SignedOut, await browser.OpenAsync("/account"));
        await SignInAsync("sister", browser: browser);
        foreach (var file in _keys.GetFiles()) file.Delete();
        await RestartWebAsync();
        Assert.Contains(SignedOut, await Browser(cookies).OpenAsync("/account"));
    }

    [PostgresFact]
    public async Task TokensFromBeforeTheUpgrade_StayValid_UntilTheSessionsAreEnded()
    {
        var user = await AddStaffAsync("sister", UserRoles.Nurse);
        var users = Service<IUserService>();
        Assert.True(await users.IsCurrentAsync(user.Id, UserRoles.Nurse, sessionStamp: null)); // such tokens have no stamp
        Assert.False(await users.IsCurrentAsync(user.Id, UserRoles.Admin, null));
        Assert.False(await users.IsCurrentAsync(user.Id, UserRoles.Nurse, Guid.NewGuid()));
        await users.SetActiveAsync(user.Id, false);
        await users.SetActiveAsync(user.Id, true);
        Assert.False(await users.IsCurrentAsync(user.Id, UserRoles.Nurse, null));
        Assert.True(await users.IsCurrentAsync(user.Id, UserRoles.Nurse, (await ReadAsync(user.Id)).SessionStamp));
    }

    private sealed class LogCollector : ILoggerProvider, ILogger
    {
        private readonly ConcurrentQueue<string> _lines = new();
        public string Text => string.Join('\n', _lines);
        public ILogger CreateLogger(string categoryName) => this;
        public void Dispose() { }
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            _lines.Enqueue(formatter(state, exception) + exception);
    }
}
