using HospitalMS.Business.Email;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Business.Sms;
using HospitalMS.Common.Constants;
using HospitalMS.Common.Time;
using HospitalMS.Data.Persistence.Entities;
using HospitalMS.Web;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using MimeKit;

namespace HospitalMS.Tests.UnitTests;

public sealed class MessageTextTests
{
    private static readonly Dictionary<string, string?> Values = new()
    {
        ["hospital"] = "St Anne's", ["date"] = "Monday, 4 January 2027", ["time"] = "09:30", ["phone"] = "024 270 0000", ["link"] = "https://hospital.example/portal"
    };

    public static TheoryData<string, string> Messages()
    {
        var all = new TheoryData<string, string>();
        foreach (var channel in MessageChannel.All) foreach (var kind in MessageTexts.KindsFor(channel)) all.Add(channel, kind);
        return all;
    }

    [Theory]
    [MemberData(nameof(Messages))]
    public void BuiltInWords_AreAccepted_AndFillCompletely(string channel, string kind)
    {
        var text = MessageTexts.BuiltIn(kind, channel);
        Assert.Equal(text, MessageTexts.Check(kind, channel, text.Subject, text.Text));
        var full = MessageTexts.Fill($"{text.Subject}\n{text.Text}", Values);
        Assert.DoesNotContain("{", full);
        Assert.Contains("St Anne's", full);
        if (channel == MessageChannel.Sms) Assert.True(full.Length <= 160, "It should fit into one text message.");
    }

    [Theory]
    [MemberData(nameof(Messages))]
    public void WithoutATelephoneNumberOrLink_NoLineIsLeftHalfEmpty(string channel, string kind)
    {
        var text = MessageTexts.Fill(MessageTexts.BuiltIn(kind, channel).Text, new Dictionary<string, string?>(Values) { ["phone"] = " ", ["link"] = null });
        Assert.DoesNotContain("Call", text);
        Assert.DoesNotContain("{", text);
        Assert.DoesNotContain("\n\n\n", text);
        Assert.NotEmpty(text);
    }

    [Theory]
    [InlineData("Dear {patient}, come on {date}")]
    [InlineData("Dr {doctor} expects you: {reason}")]
    [InlineData("{}")]
    [InlineData("")]
    [InlineData("Call {phone}")] // nothing would be left without a number
    [InlineData("bell \a")]
    public void WordsThatCannotBeSent_AreRefused(string text) =>
        Assert.Throws<ArgumentException>(() => MessageTexts.Check(NotificationKind.AppointmentBooked, MessageChannel.Email, "Appointment", text));

    [Fact]
    public void Limits_AndUnknownMessages_AreRefused()
    {
        Assert.Throws<ArgumentException>(() => MessageTexts.Check(NotificationKind.AppointmentBooked, MessageChannel.Email, "a\nBcc: x@y.example", "text"));
        Assert.Throws<ArgumentException>(() => MessageTexts.Check(NotificationKind.AppointmentBooked, MessageChannel.Email, " ", "text"));
        Assert.Throws<ArgumentException>(() => MessageTexts.Check(NotificationKind.AppointmentBooked, MessageChannel.Sms, null, new string('a', MessageTexts.MaxSms + 1)));
        Assert.Throws<ArgumentException>(() => MessageTexts.Check(NotificationKind.LinkApproved, MessageChannel.Sms, null, "text"));
        Assert.Throws<ArgumentException>(() => MessageTexts.Check(AccountMessageKind.PasswordReset, MessageChannel.Email, "a", "text"));
    }

    [Theory]
    [InlineData("077 123 4567", "+263771234567")]
    [InlineData("+263 (77) 123-4567", "+263771234567")]
    [InlineData("00263771234567", "+263771234567")]
    [InlineData("771234567", null)] // nobody can say which country this is
    [InlineData("+0771234567", null)]
    [InlineData("n/a", null)]
    [InlineData(null, null)]
    public void PhoneNumbers_BecomeInternational(string? typed, string? expected) =>
        Assert.Equal(expected, new SmsOptions(CountryCode: "+263").Normalize(typed));

    [Fact]
    public void WithoutACountry_LocalNumbersAreNotGuessed()
    {
        Assert.Null(new SmsOptions().Normalize("077 123 4567"));
        Assert.Equal("+263771234567", new SmsOptions().Normalize("+263 77 123 4567"));
    }

    private static SmsOptions Options(string environment, params (string Key, string Value)[] settings) => SmsOptions.FromConfiguration(
        new ConfigurationBuilder().AddInMemoryCollection(settings.ToDictionary(s => $"Sms:{s.Key}", string? (s) => s.Value)).Build(),
        new HostingEnvironment { EnvironmentName = environment });

    [Fact]
    public void TextMessages_AreOff_AndTheFolderIsForDevelopmentOnly()
    {
        Assert.False(new SmsSender(Options(Environments.Production)).IsConfigured);
        Assert.False(new SmsSender(Options(Environments.Production, ("Provider", ""))).IsConfigured);
        Assert.True(new SmsSender(Options(Environments.Development, ("Provider", "folder"), ("Folder", "x"))).IsConfigured);
        Assert.Throws<InvalidOperationException>(() => Options(Environments.Production, ("Provider", "Folder"), ("Folder", "x")));
        Assert.Throws<InvalidOperationException>(() => Options(Environments.Development, ("Provider", "Folder")));
        Assert.Throws<InvalidOperationException>(() => Options(Environments.Development, ("Provider", "Carrier")));
        Assert.Throws<InvalidOperationException>(() => Options(Environments.Development, ("CountryCode", "263")));
    }

    [Fact]
    public void Problems_AreToldWithoutTheAddress_OrTheServersWords()
    {
        var mailbox = new MailboxAddress("", "jane@patients.example");
        foreach (var (ex, permanent, everybody) in new (Exception, bool, bool)[]
                 {
                     (new SmtpCommandException(SmtpErrorCode.RecipientNotAccepted, SmtpStatusCode.MailboxUnavailable, mailbox, "no jane@patients.example"), true, false),
                     (new SmtpCommandException(SmtpErrorCode.RecipientNotAccepted, SmtpStatusCode.MailboxBusy, mailbox, "jane@patients.example is busy"), false, false),
                     (new SmtpCommandException(SmtpErrorCode.MessageNotAccepted, SmtpStatusCode.TransactionFailed, "secret answer"), false, false),
                     (new MailKit.Security.AuthenticationException("secret"), false, true),
                     (new IOException("jane@patients.example"), false, true),
                     (new MessageRefusedException("Not an address."), true, false)
                 })
        {
            var told = MessageDeliveryService.Explain(ex);
            Assert.Equal((permanent, everybody), (told.Permanent, told.Everybody));
            Assert.DoesNotContain("jane", told.Problem);
            Assert.DoesNotContain("secret", told.Problem);
        }
    }

    [Fact]
    public void EveryNotification_HasWordsAndAChoice_ForEachRoleThatGetsIt()
    {
        var clock = new HospitalClock();
        foreach (var role in UserRoles.All)
        {
            Assert.NotEmpty(Notices.KindsFor(role));
            foreach (var kind in Notices.KindsFor(role))
            {
                var (text, url) = NotificationText.Show(new NotificationResponse(Guid.NewGuid(), kind, NotificationOutcome.Approved, Guid.NewGuid(), DateTime.UtcNow, DateTime.UtcNow, null), role, clock);
                Assert.NotEqual(ViewHelpers.Words(kind), text);
                Assert.NotEqual(ViewHelpers.Words(kind), NotificationText.Choice(kind, role));
                Assert.True(url is null || url.StartsWith('/'));
                if (role == UserRoles.Patient) Assert.StartsWith("/portal", url);
            }
        }
        Assert.Empty(Notices.KindsFor(null));
    }
}
