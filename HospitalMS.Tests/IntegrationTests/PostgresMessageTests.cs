using HospitalMS.Business;
using HospitalMS.Business.Email;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Business.Sms;
using HospitalMS.Common.Auth;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>Notifications, reminders and the outbox on PostgreSQL. Senders are fakes; nothing leaves the test.</summary>
public sealed class PostgresMessageTests : IAsyncLifetime
{
    private readonly PostgresDatabase _database = new();
    private readonly FakeSender _email = new(), _sms = new();
    private readonly MovingTime _time = new(DateTime.UtcNow.Date.AddDays(1).AddHours(8));
    private HospitalClock _clock = null!;
    private User _clerk = null!, _doctor = null!, _account = null!;
    private Patient _patient = null!;

    private DateTime Soon => _time.Now.AddDays(3);

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        if (PostgresDatabase.Server is null) return;
        _clock = new HospitalClock(time: _time);
        await using var db = _database.CreateContext();
        await db.Database.MigrateAsync();
        db.AddRange(
            _clerk = TestFixtures.CreateUser(role: UserRoles.Receptionist, username: "clerk"),
            _doctor = TestFixtures.CreateUser(role: UserRoles.Doctor, username: "doctor"),
            _patient = TestFixtures.CreatePatient(email: "jane@patients.example"));
        _patient.PhoneNumber = "+263 77 123 4567";
        _account = TestFixtures.CreateUser(role: UserRoles.Patient, username: "jane");
        _account.LinkedPatientId = _patient.Id;
        db.Add(_account);
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => _database.DisposeAsync();

    private sealed class MovingTime(DateTime now) : TimeProvider
    {
        public DateTime Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => new(Now);
    }

    private sealed class FakeSender : IEmailSender, ISmsSender
    {
        public System.Collections.Concurrent.ConcurrentQueue<(string To, string? Subject, string Text, Guid? Id)> Sent { get; } = [];
        public Exception? Problem { get; set; }
        public bool IsConfigured { get; set; } = true;
        public Func<Task>? Before { get; set; }

        public Task SendAsync(EmailMessage m, CancellationToken cancellationToken = default) => TakeAsync((m.To, m.Subject, m.Text, m.Id));
        public Task SendAsync(SmsMessage m, CancellationToken cancellationToken = default) => TakeAsync((m.To, null, m.Text, m.Id));

        private async Task TakeAsync((string, string?, string, Guid?) message)
        {
            if (Before is not null) await Before();
            if (Problem is not null) throw Problem;
            Sent.Enqueue(message);
        }
    }

    private async Task ChooseAsync(IReadOnlyList<string>? email = null, IReadOnlyList<string>? sms = null, int hours = 24)
    {
        await using var db = _database.CreateContext();
        await db.HospitalSettings.ExecuteDeleteAsync();
        foreach (var (key, value) in new[]
                 {
                     (HospitalSetting.MessagesByEmail, string.Join(',', email ?? [])), (HospitalSetting.MessagesBySms, string.Join(',', sms ?? [])),
                     (HospitalSetting.ReminderHours, $"{hours}")
                 })
            db.HospitalSettings.Add(new HospitalSetting { Key = key, Value = value, UpdatedAtUtc = _time.Now, UpdatedByUserId = _clerk.Id });
        await db.SaveChangesAsync();
    }

    private async Task<T> AsClerkAsync<T>(Func<AppointmentService, Task<T>> act)
    {
        await using var db = _database.CreateContext();
        return await act(TestServices.Appointments(db, _clock, new TestUser(_clerk.Id, _clerk.Role)));
    }

    private Task<AppointmentResponse> BookAsync(DateTime? at = null, Guid? doctorId = null) =>
        AsClerkAsync(s => s.CreateAsync(new CreateAppointmentRequest(_patient.Id, doctorId ?? _doctor.Id, at ?? Soon, Reason: "Private reason")));

    private async Task<int> DeliverAsync()
    {
        await using var db = _database.CreateContext();
        var site = new AccountOptions { SiteUrl = new Uri("https://hospital.example") };
        var hospital = new HospitalIdentity(1, "St Anne's", Phone: "024 270 0000");
        var accounts = new AccountRecoveryService(db, new PasswordHasher(), null!, null!, site, _email, new MessageSignal(), hospital);
        return await new MessageDeliveryService(db, _email, _sms, new SmsOptions(), accounts, site, hospital, _clock, NullLogger<MessageDeliveryService>.Instance).DeliverDueAsync();
    }

    private async Task<int> RemindAsync()
    {
        await using var db = _database.CreateContext();
        return await new AppointmentReminderService(db, _clock).AddDueAsync();
    }

    private async Task<List<OutboxMessage>> OutboxAsync()
    {
        await using var db = _database.CreateContext();
        return await db.OutboxMessages.AsNoTracking().OrderBy(m => m.CreatedAtUtc).ThenBy(m => m.Channel).ToListAsync();
    }

    private async Task<List<string>> NoticesAsync(User user)
    {
        await using var db = _database.CreateContext();
        return await db.Notifications.Where(n => n.UserId == user.Id).OrderBy(n => n.CreatedAtUtc).Select(n => n.Kind).ToListAsync();
    }

    [PostgresFact]
    public async Task AnAppointment_IsToldToPatientAndDoctor_AndSentOnlyAsTheHospitalChose()
    {
        await BookAsync();
        Assert.Empty(await OutboxAsync()); // nothing leaves before an Admin chose it
        Assert.Equal([NotificationKind.AppointmentBooked], await NoticesAsync(_account));
        Assert.Equal([NotificationKind.AppointmentBooked], await NoticesAsync(_doctor));
        Assert.Empty(await NoticesAsync(_clerk)); // who did it knows

        await ChooseAsync([NotificationKind.AppointmentBooked, NotificationKind.AppointmentCancelled], [NotificationKind.AppointmentBooked]);
        var appointment = await BookAsync(Soon.AddHours(2));
        Assert.Equal(2, await DeliverAsync());
        Assert.Equal(0, await DeliverAsync());
        var mail = Assert.Single(_email.Sent);
        var text = Assert.Single(_sms.Sent);
        Assert.Equal(("jane@patients.example", "+263771234567"), (mail.To, text.To));
        foreach (var words in new[] { mail.Subject + mail.Text, text.Text })
        {
            Assert.Contains("St Anne's", words);
            foreach (var secret in new[] { _patient.FirstName, _patient.LastName, _patient.MedicalRecordNumber, "Private reason", "doctor", "General" }) Assert.DoesNotContain(secret, words);
        }
        Assert.Contains(Soon.AddHours(2).ToString("HH:mm"), text.Text);
        Assert.Contains("https://hospital.example/portal/appointments", mail.Text);

        await AsClerkAsync(s => s.CancelAsync(appointment.Id, new CancelAppointmentRequest("Private reason")));
        Assert.Equal(1, await DeliverAsync());
        Assert.Contains("cancelled", _email.Sent.Last().Text);
        Assert.DoesNotContain("Private", _email.Sent.Last().Text);
        Assert.All(await OutboxAsync(), m => Assert.Equal((OutboxStatus.Sent, 1, null), (m.Status, m.Attempts, m.Problem)));
    }

    [PostgresFact]
    public async Task ARefusedBooking_TellsNobody()
    {
        await ChooseAsync([NotificationKind.AppointmentBooked]);
        await BookAsync();
        await Assert.ThrowsAnyAsync<Exception>(() => BookAsync());
        Assert.Single(await OutboxAsync());
        Assert.Single(await NoticesAsync(_doctor));
    }

    [PostgresFact]
    public async Task ANewTimeOrDoctor_IsTold_ButAnotherLengthIsNot()
    {
        var other = TestFixtures.CreateUser(role: UserRoles.Doctor, username: "other");
        await using (var db = _database.CreateContext()) { db.Add(other); await db.SaveChangesAsync(); }
        var a = await BookAsync();
        var at = a.ScheduledAtUtc;
        Task<AppointmentResponse> ChangeAsync(DateTime time, int minutes, Guid? doctor = null) => AsClerkAsync(s => s.UpdateAsync(a.Id, new UpdateAppointmentRequest(time, minutes, "General", null, null, doctor)));

        await ChangeAsync(at, 45);
        Assert.Single(await NoticesAsync(_account));
        await ChangeAsync(at.AddHours(1), 45);
        await ChangeAsync(at.AddHours(1), 45, other.Id);

        Assert.Equal([NotificationKind.AppointmentBooked, NotificationKind.AppointmentMoved, NotificationKind.AppointmentMoved], await NoticesAsync(_account));
        Assert.Equal([NotificationKind.AppointmentBooked, NotificationKind.AppointmentMoved, NotificationKind.AppointmentCancelled], await NoticesAsync(_doctor));
        Assert.Equal([NotificationKind.AppointmentBooked], await NoticesAsync(other));
    }

    [PostgresFact]
    public async Task WhatChangedBeforeItWasSent_IsNotSent()
    {
        await ChooseAsync([NotificationKind.AppointmentBooked, NotificationKind.AppointmentMoved], [NotificationKind.AppointmentBooked]);
        var a = await BookAsync();
        await AsClerkAsync(s => s.UpdateAsync(a.Id, new UpdateAppointmentRequest(a.ScheduledAtUtc.AddHours(2), 30, "General", null, null)));
        Assert.Equal(1, await DeliverAsync());
        Assert.Contains("has changed", Assert.Single(_email.Sent).Text); // not the time that no longer holds

        // Somebody who says no after the message was written gets nothing more.
        await BookAsync(Soon.AddDays(1));
        await using (var db = _database.CreateContext()) await db.Patients.ExecuteUpdateAsync(p => p.SetProperty(x => x.NoEmails, true).SetProperty(x => x.NoSms, true));
        Assert.Equal(0, await DeliverAsync());
        Assert.Empty(_sms.Sent);
        var before = (await OutboxAsync()).Count;
        await BookAsync(Soon.AddDays(2));
        Assert.Equal(before, (await OutboxAsync()).Count);
        Assert.Equal(4, (await NoticesAsync(_account)).Count); // the application itself still tells
    }

    [PostgresFact]
    public async Task ServersAtTheSameTime_SendEachMessageOnce()
    {
        await ChooseAsync([NotificationKind.AppointmentBooked], [NotificationKind.AppointmentBooked]);
        for (var i = 0; i < 6; i++) await BookAsync(Soon.AddHours(i));
        _email.Before = _sms.Before = () => Task.Delay(20);

        var sent = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(DeliverAsync)));

        Assert.Equal(12, sent.Sum() + (await FinishAsync()));
        Assert.Equal((6, 6), (_email.Sent.Count, _sms.Sent.Count));
        Assert.Equal(12, _email.Sent.Concat(_sms.Sent).Select(m => m.Id).Distinct().Count());
        async Task<int> FinishAsync() => await DeliverAsync();
    }

    [PostgresFact]
    public async Task AServerThatIsAway_IsTriedAgainLater_UntilItIsBack()
    {
        await ChooseAsync([NotificationKind.AppointmentBooked]);
        await BookAsync();
        await BookAsync(Soon.AddHours(1));
        _email.Problem = new IOException("no route to jane@patients.example");

        Assert.Equal(0, await DeliverAsync());
        var waiting = await OutboxAsync();
        Assert.Equal([0, 1], waiting.Select(m => m.Attempts).Order()); // the second would only meet the same problem
        var tried = waiting.Single(m => m.Attempts == 1);
        Assert.Equal((OutboxStatus.Waiting, _time.Now.AddMinutes(1)), (tried.Status, tried.NextAttemptAtUtc));
        Assert.Equal("The server that sends the messages could not be reached.", tried.Problem);

        _email.Problem = null;
        Assert.Equal(1, await DeliverAsync()); // the other one; the first is not due yet
        _time.Now = _time.Now.AddMinutes(1);
        Assert.Equal(1, await DeliverAsync());
        Assert.All(await OutboxAsync(), m => Assert.Equal((OutboxStatus.Sent, null), (m.Status, m.Problem)));
    }

    [PostgresFact]
    public async Task AfterTheLastAttempt_OrWhenItIsPointless_TheMessageHasFailed_AndCanBeTriedAgain()
    {
        await ChooseAsync([NotificationKind.AppointmentBooked], [NotificationKind.AppointmentBooked]);
        await using (var db = _database.CreateContext()) await db.Patients.ExecuteUpdateAsync(p => p.SetProperty(x => x.PhoneNumber, "none"));
        await BookAsync();
        _email.Problem = new IOException();
        for (var i = 0; i <= MessageDeliveryService.Pauses.Length; i++)
        {
            await DeliverAsync();
            if (i < MessageDeliveryService.Pauses.Length) _time.Now += MessageDeliveryService.Pauses[i];
        }
        var (mail, text) = ((await OutboxAsync()).Single(m => m.Channel == MessageChannel.Email), (await OutboxAsync()).Single(m => m.Channel == MessageChannel.Sms));
        Assert.Equal((OutboxStatus.Failed, 8), (mail.Status, mail.Attempts));
        Assert.Equal((OutboxStatus.Failed, 1), (text.Status, text.Attempts)); // that number never works
        Assert.Contains("mobile number", text.Problem);

        _email.Problem = null;
        await using (var db = _database.CreateContext())
        {
            var admin = new MessageAdminService(db, _email, _sms, new AccountOptions(), HospitalIdentity.Default, _clock, new TestUser(_clerk.Id, UserRoles.Admin), new MessageSignal());
            Assert.Equal(2, (await admin.SearchAsync(new ListQuery("jane doe", OutboxStatus.Failed))).Total);
            Assert.Equal(1, (await admin.SearchAsync(new ListQuery(Status: OutboxStatus.Failed), MessageChannel.Sms)).Total);
            await admin.RetryAsync(mail.Id);
            await admin.SetAsideAsync(text.Id);
            await Assert.ThrowsAsync<InvalidOperationException>(() => admin.SetAsideAsync(text.Id));
            await Assert.ThrowsAsync<InvalidOperationException>(() => admin.RetryAsync(text.Id));
        }
        Assert.Equal(1, await DeliverAsync());
        Assert.Equal([OutboxStatus.Sent, OutboxStatus.NotNeeded], (await OutboxAsync()).Select(m => m.Status));
    }

    [PostgresFact]
    public async Task AfterACrashWhileSending_ItIsTriedAgain_WithTheSameName()
    {
        await ChooseAsync([NotificationKind.AppointmentBooked]);
        await BookAsync();
        // The program ended after it took the message and before it could say what became of it.
        await using (var db = _database.CreateContext())
            await db.OutboxMessages.ExecuteUpdateAsync(m => m.SetProperty(x => x.Attempts, 1).SetProperty(x => x.NextAttemptAtUtc, _time.Now + MessageDeliveryService.Claim));

        Assert.Equal(0, await DeliverAsync());
        _time.Now += MessageDeliveryService.Claim;
        Assert.Equal(1, await DeliverAsync());
        Assert.Equal((await OutboxAsync()).Single().Id, _email.Sent.Single().Id);
    }

    [PostgresFact]
    public async Task WhatIsTooLate_IsNotSent_AndCannotBeTriedAgain()
    {
        await ChooseAsync([NotificationKind.AppointmentBooked]);
        await BookAsync();
        _email.IsConfigured = false; // switched off at the server
        Assert.Equal(0, await DeliverAsync());
        Assert.Equal(OutboxStatus.Waiting, (await OutboxAsync()).Single().Status);

        (_email.IsConfigured, _time.Now) = (true, Soon.AddMinutes(1));
        Assert.Equal(0, await DeliverAsync());
        var late = (await OutboxAsync()).Single();
        Assert.Equal((OutboxStatus.Failed, "It could not be sent in time."), (late.Status, late.Problem));
        await using var db = _database.CreateContext();
        var admin = new MessageAdminService(db, _email, _sms, new AccountOptions(), HospitalIdentity.Default, _clock, new TestUser(_clerk.Id, UserRoles.Admin), new MessageSignal());
        await Assert.ThrowsAsync<InvalidOperationException>(() => admin.RetryAsync(late.Id));
        Assert.Empty(_email.Sent);
    }

    [PostgresFact]
    public async Task Reminders_GoOutOnce_ForTheTimeThatHolds()
    {
        await ChooseAsync([NotificationKind.AppointmentReminder], hours: 24);
        var a = await BookAsync();
        var cancelled = await BookAsync(Soon.AddHours(1));
        await AsClerkAsync(s => s.CancelAsync(cancelled.Id, new CancelAppointmentRequest("x")));
        Assert.Equal(0, await RemindAsync()); // three days are left

        _time.Now = a.ScheduledAtUtc.AddHours(-23);
        var late = await BookAsync(a.ScheduledAtUtc.AddHours(-3)); // whoever books today knows it
        Assert.Equal(1, (await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(RemindAsync)))).Sum());
        Assert.Equal(1, await DeliverAsync());
        Assert.Contains("reminder", Assert.Single(_email.Sent).Text);
        Assert.Single(await NoticesAsync(_account), NotificationKind.AppointmentReminder);
        Assert.DoesNotContain(NotificationKind.AppointmentReminder, await NoticesAsync(_doctor));

        // Moved to another day, it gets a reminder for that day.
        await AsClerkAsync(s => s.UpdateAsync(a.Id, new UpdateAppointmentRequest(a.ScheduledAtUtc.AddDays(4), 30, "General", null, null)));
        Assert.Equal(0, await RemindAsync());
        _time.Now = a.ScheduledAtUtc.AddDays(4).AddHours(-2);
        Assert.Equal(1, await RemindAsync());
        Assert.NotEqual(late.Id, a.Id);
    }

    [PostgresFact]
    public async Task ADeletedAppointment_CountsAsCancelled()
    {
        await ChooseAsync([NotificationKind.AppointmentCancelled]);
        var a = await BookAsync();
        await AsClerkAsync(async s => { await s.DeleteAsync(a.Id); return true; });
        Assert.Equal(1, await DeliverAsync());
        Assert.Contains("is cancelled", Assert.Single(_email.Sent).Text);
        Assert.Equal(NotificationKind.AppointmentCancelled, (await NoticesAsync(_account)).Last());
    }

    [PostgresFact]
    public async Task People_ReadAndMute_OnlyTheirOwn()
    {
        await BookAsync();
        await BookAsync(Soon.AddHours(1));
        await using var db = _database.CreateContext();
        var patient = new NotificationService(db, new TestUser(_account.Id, UserRoles.Patient));
        var doctor = new NotificationService(db, new TestUser(_doctor.Id, UserRoles.Doctor));

        var mine = await patient.GetAsync(false, 1, 25);
        Assert.Equal((2, 2), (mine.Page.Total, mine.Unread));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => doctor.MarkReadAsync(mine.Page.Items[0].Id));
        var read = await patient.MarkReadAsync(mine.Page.Items[0].Id);
        Assert.Equal(read.ReadAtUtc, (await patient.MarkReadAsync(read.Id)).ReadAtUtc); // stays when it was first read
        Assert.Equal((1, 1), ((await patient.GetAsync(true, 1, 25)).Page.Total, (await patient.GetAsync(false, 1, 1)).Unread));

        await patient.MarkAllReadAsync(_time.Now.AddMinutes(-1)); // a page that was loaded before they came
        Assert.Equal(1, (await patient.GetAsync(true, 1, 25)).Unread);
        await patient.MarkAllReadAsync(_time.Now);
        Assert.Equal((0, 2), ((await patient.GetAsync(true, 1, 25)).Unread, (await doctor.GetAsync(true, 1, 25)).Unread));

        await Assert.ThrowsAsync<ArgumentException>(() => doctor.SetPreferencesAsync(new([NotificationKind.StockShortage])));
        var choices = await doctor.SetPreferencesAsync(new([NotificationKind.AppointmentBooked], new ContactChoice(false, false)));
        Assert.Null(choices.Contact); // staff have no patient record here
        Assert.False(choices.Choices.Single(c => c.Kind == NotificationKind.AppointmentBooked).On);
        await BookAsync(Soon.AddHours(2));
        Assert.Equal((2, 3), ((await NoticesAsync(_doctor)).Count, (await NoticesAsync(_account)).Count));

        Assert.False((await patient.SetPreferencesAsync(new([], new ContactChoice(false, true)))).Contact!.Emails);
        await using var check = _database.CreateContext();
        var record = await check.Patients.SingleAsync();
        Assert.Equal((true, false), (record.NoEmails, record.NoSms));
    }

    [PostgresFact]
    public async Task TheSameEvent_IsStoredOncePerPerson_AndReachesEveryoneInTheRole()
    {
        var colleague = TestFixtures.CreateUser(role: UserRoles.Receptionist, username: "colleague");
        var gone = TestFixtures.CreateUser(role: UserRoles.Receptionist, username: "gone");
        gone.IsActive = false;
        await using var db = _database.CreateContext();
        db.AddRange(colleague, gone);
        await db.SaveChangesAsync();
        for (var i = 0; i < 2; i++)
        {
            await db.NotifyRoleAsync(NotificationKind.LinkRequested, "same", UserRoles.Receptionist, null, _time.Now, default);
            await db.NotifyRoleAsync(NotificationKind.LinkRequested, "same", UserRoles.Receptionist, null, _time.Now, default);
            await db.SaveChangesAsync();
        }
        Assert.Equal([_clerk.Id, colleague.Id], (await db.Notifications.Select(n => n.UserId).ToListAsync()).OrderBy(id => id != _clerk.Id));
        db.Notifications.Add(new Notification { UserId = _clerk.Id, Kind = "x", EventKey = "same", CreatedAtUtc = _time.Now });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [PostgresFact]
    public async Task Admins_ChooseWhatIsSent_AndTheWords()
    {
        await using var db = _database.CreateContext();
        MessageAdminService Admin(bool ready) => new(db, _email, new FakeSender { IsConfigured = ready }, new AccountOptions(), new HospitalIdentity(1, "St Anne's"), _clock, new TestUser(_clerk.Id, UserRoles.Admin), new MessageSignal());
        var all = new MessageChoices(MessageTexts.KindsFor(MessageChannel.Email), MessageTexts.KindsFor(MessageChannel.Sms), 48);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Admin(false).SetChoicesAsync(new(all, MessageChoices.None))); // no provider
        await Assert.ThrowsAsync<ArgumentException>(() => Admin(true).SetChoicesAsync(new(all with { ReminderHours = 0 }, MessageChoices.None)));
        await Assert.ThrowsAsync<ArgumentException>(() => Admin(true).SetChoicesAsync(new(all with { Sms = [NotificationKind.LinkApproved] }, MessageChoices.None)));
        await Admin(true).SetChoicesAsync(new(all, MessageChoices.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Admin(true).SetChoicesAsync(new(MessageChoices.None, MessageChoices.None))); // someone else was first
        var saved = await Admin(false).GetSettingsAsync();
        Assert.Equal((6, 4, 48, false), (saved.Choices.Email.Count, saved.Choices.Sms.Count, saved.Choices.ReminderHours, saved.SmsReady));

        const string kind = NotificationKind.AppointmentBooked;
        var builtIn = saved.Templates.Single(t => t.Kind == kind && t.Channel == MessageChannel.Email);
        await Assert.ThrowsAsync<ArgumentException>(() => Admin(true).SetTemplateAsync("Email", kind, new("Hi", "For {patient}", builtIn.Subject, builtIn.Text)));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Admin(true).SetTemplateAsync("Fax", kind, new("Hi", "x", null, null)));
        await Admin(true).SetTemplateAsync("Email", kind, new("Our own", "See you on {date}.", builtIn.Subject, builtIn.Text));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Admin(true).SetTemplateAsync("Email", kind, new("Late", "x", builtIn.Subject, builtIn.Text)));

        await BookAsync();
        Assert.Equal(2, await DeliverAsync());
        Assert.Equal(("Our own", $"See you on {Soon:dddd, d MMMM yyyy}."), (_email.Sent.Single().Subject, _email.Sent.Single().Text));

        await Admin(true).SetTemplateAsync("Email", kind, new(null, null, "Our own", "See you on {date}."));
        Assert.Empty(await db.MessageTemplates.AsNoTracking().ToListAsync());
    }
}
