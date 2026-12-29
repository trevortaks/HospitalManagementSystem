using System.Net;
using System.Text.RegularExpressions;
using HospitalMS.Business.Models;
using HospitalMS.Common.Constants;
using HospitalMS.Data.Persistence.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using MimeKit;

namespace HospitalMS.Tests.IntegrationTests;

/// <summary>Notifications, emails and text messages through the pages, with the worker of the API. Messages become files.</summary>
public sealed class MessageWorkflowTests() : WebWorkflow("Africa/Harare")
{
    private readonly DirectoryInfo _mail = Directory.CreateTempSubdirectory("hms-mail-"), _texts = Directory.CreateTempSubdirectory("hms-texts-");

    protected override void ConfigureApi(IWebHostBuilder host)
    {
        foreach (var (key, value) in new[]
                 {
                     ("Email:Provider", "Folder"), ("Email:Folder", _mail.FullName), ("Email:From", "no-reply@hospital.example"), ("Accounts:SiteUrl", "https://hospital.example"),
                     ("Sms:Provider", "Folder"), ("Sms:Folder", _texts.FullName), ("Sms:CountryCode", "+263")
                 })
            host.UseSetting(key, value);
    }

    public override async Task DisposeAsync()
    {
        await base.DisposeAsync();
        _mail.Delete(recursive: true);
        _texts.Delete(recursive: true);
    }

    private async Task WaitAsync(Func<OutboxMessage, bool> done, int count)
    {
        for (var i = 0; i < 150; i++)
        {
            await using (var context = CreateContext())
                if ((await context.OutboxMessages.AsNoTracking().ToListAsync()).Count(done) >= count) return;
            await Task.Delay(100);
        }
        throw new TimeoutException("The worker did not do it.");
    }

    [PostgresFact]
    public async Task FromTheAdminsChoice_ToTheMessage_AndTheNotification()
    {
        const string settings = "/settings/messages";
        await AddStaffAsync("boss", UserRoles.Admin);
        await AddStaffAsync("clerk", UserRoles.Receptionist);
        var doctor = await AddStaffAsync("dr", UserRoles.Doctor);
        var (record, jane) = await AddPatientAccountAsync("jane", "Jane");
        await using (var context = CreateContext()) await context.Patients.ExecuteUpdateAsync(p => p.SetProperty(x => x.PhoneNumber, "077 123 4567").SetProperty(x => x.Email, "jane@patients.example"));
        var boss = await SignInAsync("boss");
        var clerk = await SignInAsync("clerk");

        // Only Admins choose, and what they choose is what goes out.
        Assert.Equal(HttpStatusCode.Forbidden, await clerk.StatusAsync(settings));
        Assert.Equal(HttpStatusCode.Forbidden, await jane.StatusAsync("/messages"));
        Assert.DoesNotContain("checked", Regex.Match(await boss.OpenAsync(settings), "message-choices.*?</table>", RegexOptions.Singleline).Value);
        (string, string)[] chosen = [("Form.Email", "AppointmentBooked"), ("Form.Sms", "AppointmentBooked"), ("Form.ReminderHours", "12"), ("Previous.ReminderHours", "24")];
        Assert.Contains("The choices are saved", await boss.SubmitAsync(settings, settings, chosen));
        Assert.Contains("Someone else changed this", await boss.SubmitAsync(settings, settings, chosen));
        var page = await boss.OpenAsync(settings);
        Assert.Contains("name=\"Form.ReminderHours\" type=\"number\" min=\"1\" max=\"168\" step=\"1\" value=\"12\"", page);
        Assert.Contains("{hospital}: you have an appointment", page);
        (string, string)[] own = [("Channel", "Sms"), ("Kind", "AppointmentBooked"), ("PreviousText", "{hospital}: you have an appointment on {date} at {time}.\nQuestions: {phone}")];
        page = await boss.SubmitAsync(settings, $"{settings}/words", [.. own, ("Text", "Dr {doctor} waits")]);
        Assert.Contains("{doctor} cannot be filled in", page);
        Assert.Contains("Dr {doctor} waits</textarea>", page); // what was typed is not lost
        Assert.Contains("The words are saved", await boss.SubmitAsync(settings, $"{settings}/words", [.. own, ("Text", "Come on {date} at {time}. {hospital}")]));

        await using (var context = CreateContext())
        {
            var log = await context.AuditEntries.Where(l => l.EntityType == nameof(MessageTemplate) || l.EntityType == nameof(HospitalSetting)).ToListAsync();
            Assert.Contains(log, l => l.EntityType == nameof(MessageTemplate));
            Assert.Contains(log, l => l.EntityType == nameof(HospitalSetting));
        }

        var at = DateTime.UtcNow.Date.AddDays(2).AddHours(7).AddMinutes(30); // 09:30 in Harare
        await clerk.SubmitAsync("/appointments/create", "/appointments/create", ("PatientId", record.Id.ToString()), ("DoctorUserId", doctor.Id.ToString()),
            ("StartsAt", at.AddHours(2).ToString("yyyy-MM-ddTHH:mm")), ("EndsAt", at.AddHours(2.5).ToString("yyyy-MM-ddTHH:mm")), ("Type", "General"), ("Reason", "Private reason"));
        await using (var context = CreateContext()) Assert.Equal(at, (await context.Appointments.SingleAsync()).ScheduledAtUtc);
        await WaitAsync(m => m.Status == OutboxStatus.Sent, 2);
        var text = await File.ReadAllTextAsync(Assert.Single(_texts.GetFiles()).FullName);
        Assert.StartsWith("+263771234567\nCome on ", text);
        Assert.Contains("at 09:30.", text);
        var mail = MimeMessage.Load(Assert.Single(_mail.GetFiles("*.eml")).FullName);
        Assert.Contains("https://hospital.example/portal/appointments", mail.TextBody);
        Assert.DoesNotContain("Private", mail.ToString());

        page = await boss.OpenAsync("/messages?text=jane&channel=Sms");
        Assert.Contains(">Sent<", page);
        Assert.DoesNotContain("+263", page);
        Assert.Contains("No messages", await boss.OpenAsync("/messages?status=Failed"));

        // Jane reads it; the doctor cannot open hers.
        var bell = await jane.OpenAsync("/attention");
        Assert.Contains("data-attention-unread=\"1\"", bell);
        Assert.Contains("Your appointment is booked", bell);
        Assert.DoesNotContain("Waiting for you", bell);
        var open = Regex.Match(bell, "/notifications/[0-9a-f-]{36}/open").Value;
        var dr = await SignInAsync("dr");
        Assert.Contains("New appointment with you", await dr.OpenAsync("/attention"));
        Assert.Contains("The record was not found", await dr.SubmitAsync("/notifications", open));
        Assert.Contains("data-attention-unread=\"1\"", await jane.OpenAsync("/attention"));
        Assert.Contains("My Appointments", await jane.SubmitAsync("/notifications", open));
        Assert.Contains("data-attention-unread=\"0\"", await jane.OpenAsync("/attention"));
        Assert.Contains("Nothing unread", await jane.OpenAsync("/notifications?unread=true"));
        Assert.Contains("Your appointment is booked", await jane.OpenAsync("/notifications"));
        Assert.Contains("You have read everything", await dr.SubmitAsync("/notifications", "/notifications/read-all", ("upTo", DateTime.UtcNow.ToString("O"))));

        // She does not want emails; staff see that on her record and can change it when she calls.
        page = await jane.SubmitAsync("/notifications/preferences", "/notifications/preferences",
            ("shown", "AppointmentBooked"), ("contact", "true"), ("sms", "true"));
        Assert.Contains("Your choices are saved", page);
        Assert.DoesNotMatch("id=\"on-AppointmentBooked\"[^>]*checked", page);
        var edit = $"/patients/{record.Id}/edit";
        page = await clerk.OpenAsync(edit);
        Assert.DoesNotMatch("name=\"EmailsAllowed\" value=\"true\" checked", page);
        Assert.Matches("name=\"SmsAllowed\" value=\"true\" checked", page);
        await clerk.SubmitAsync(edit, edit, ("FirstName", "Jane"), ("LastName", "Doe"), ("DateOfBirth", "1990-01-01"), ("Email", "jane@patients.example"), ("EmailsAllowed", "true"), ("SmsAllowed", "false"));
        await using var check = CreateContext();
        var stored = await check.Patients.SingleAsync();
        Assert.Equal((false, true), (stored.NoEmails, stored.NoSms));
    }

    [PostgresFact]
    public async Task ARecordRequest_IsToldToTheFrontDesk_AndTheAnswerToThePatient()
    {
        await AddStaffAsync("boss", UserRoles.Admin);
        await AddStaffAsync("clerk", UserRoles.Receptionist);
        var account = await AddStaffAsync("jane", UserRoles.Patient);
        var boss = await SignInAsync("boss");
        await boss.SubmitAsync("/settings/messages", "/settings/messages", ("Form.Email", "LinkRefused"), ("Form.ReminderHours", "24"), ("Previous.ReminderHours", "24"));
        var jane = await SignInAsync("jane");
        await jane.SubmitAsync("/portal/link", "/portal/link", ("Form.FirstName", "Jane"), ("Form.LastName", "Doe"), ("Form.DateOfBirth", "1990-01-01"), ("Form.PhoneNumber", "0771234567"));

        var clerk = await SignInAsync("clerk");
        var bell = await clerk.OpenAsync("/attention");
        Assert.Contains("Patient sign-ins to check", bell); // the work, as before
        Assert.Contains("Someone asks to see their patient record", bell);
        var review = Regex.Match(await clerk.OpenAsync("/patient-links"), "/patient-links/[0-9a-f-]{36}").Value;
        await clerk.SubmitAsync(review, $"{review}/reject", ("Reason", "The date of birth is another"));

        await WaitAsync(m => m.Status == OutboxStatus.Sent, 1);
        var mail = MimeMessage.Load(Assert.Single(_mail.GetFiles("*.eml")).FullName);
        Assert.Equal(account.Email, mail.To.ToString());
        Assert.DoesNotContain("date of birth", mail.TextBody);
        Assert.Contains("was refused", await jane.OpenAsync("/attention"));
    }

    [PostgresFact]
    public async Task AFailedMessage_IsShownToAdmins_UntilItIsDealtWith()
    {
        await AddStaffAsync("boss", UserRoles.Admin);
        var boss = await SignInAsync("boss");
        var record = await AddAsync(TestFixtures.CreatePatient());
        OutboxMessage Failed(DateTime expires) => new()
        {
            Channel = MessageChannel.Email, Kind = NotificationKind.AppointmentCancelled, PatientId = record.Id, SubjectId = Guid.NewGuid(), EventKey = $"{Guid.NewGuid()}",
            Status = OutboxStatus.Failed, Attempts = 8, Problem = "The mail server refuses this address.", CreatedAtUtc = DateTime.UtcNow, NextAttemptAtUtc = DateTime.UtcNow, ExpiresAtUtc = expires
        };
        var message = await AddAsync(Failed(DateTime.UtcNow.AddDays(1)));
        var late = await AddAsync(Failed(DateTime.UtcNow.AddDays(-1)));

        Assert.Contains("Emails and texts that were not sent", await boss.OpenAsync("/attention"));
        var page = await boss.OpenAsync("/messages?status=Failed");
        Assert.Contains("The mail server refuses this address.", page);
        Assert.Contains($"/messages/{message.Id}/retry", page);
        Assert.DoesNotContain($"/messages/{late.Id}/retry", page);
        Assert.Contains("too late", await boss.SubmitAsync("/messages?status=Failed", $"/messages/{late.Id}/retry"));
        Assert.Contains("tried again now", await boss.SubmitAsync("/messages?status=Failed", $"/messages/{message.Id}/retry"));
        await WaitAsync(m => m.Status == OutboxStatus.NotNeeded, 1); // no longer among the things that are sent
        Assert.Contains("All failed messages are set aside", await boss.SubmitAsync("/messages?status=Failed", "/messages/set-aside"));
        Assert.DoesNotContain("that were not sent", await boss.OpenAsync("/attention"));
    }
}
