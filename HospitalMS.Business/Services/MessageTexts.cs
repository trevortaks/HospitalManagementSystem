using System.Text.RegularExpressions;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Business.Services;

public sealed record MessageText(string? Subject, string Text);

/// <summary>
/// The words of emails and text messages. What can be filled in is limited to the placeholders below: there is none for the
/// patient's name, the doctor, the reason or anything clinical, so no wording can send those out.
/// </summary>
public static partial class MessageTexts
{
    public const int MaxSubject = 150, MaxEmail = 2000, MaxSms = 300;

    private static readonly string[] AppointmentKinds =
        [NotificationKind.AppointmentBooked, NotificationKind.AppointmentMoved, NotificationKind.AppointmentCancelled, NotificationKind.AppointmentReminder];

    /// <summary>What can be sent this way. Answers about a patient record go to the account's email address only.</summary>
    public static IReadOnlyList<string> KindsFor(string channel) => channel switch
    {
        MessageChannel.Email => [.. AppointmentKinds, NotificationKind.LinkApproved, NotificationKind.LinkRefused],
        MessageChannel.Sms => AppointmentKinds,
        _ => []
    };

    public static bool IsAppointment(string kind) => AppointmentKinds.Contains(kind);

    public static IReadOnlyList<string> PlaceholdersFor(string kind) =>
        IsAppointment(kind) ? ["hospital", "date", "time", "phone", "link"] : ["hospital", "phone", "link"];

    private const string Foot = "\n\nIf you do not want these messages, tell the reception, or switch them off in your account under Notifications.";

    public static MessageText BuiltIn(string kind, string channel) => (channel, kind) switch
    {
        (MessageChannel.Email, NotificationKind.AppointmentBooked) => new("Your appointment: {hospital}",
            "You have an appointment at {hospital} on {date} at {time}.\n\nIf you have an account with us, you can see or change it here: {link}\n\nQuestions? Call {phone}." + Foot),
        (MessageChannel.Email, NotificationKind.AppointmentMoved) => new("Your appointment has changed: {hospital}",
            "Your appointment at {hospital} has changed. It is now on {date} at {time}.\n\nIf you have an account with us, you can see it here: {link}\n\nDoes this not suit you? Call {phone}." + Foot),
        (MessageChannel.Email, NotificationKind.AppointmentCancelled) => new("Your appointment is cancelled: {hospital}",
            "Your appointment at {hospital} on {date} at {time} is cancelled.\n\nIf you have an account with us, you can book another one here: {link}\n\nQuestions? Call {phone}." + Foot),
        (MessageChannel.Email, NotificationKind.AppointmentReminder) => new("Reminder of your appointment: {hospital}",
            "This is a reminder of your appointment at {hospital} on {date} at {time}.\n\nIf you cannot come, please let us know. If you have an account with us, you can do that here: {link}\n\nOr call {phone}." + Foot),
        (MessageChannel.Email, NotificationKind.LinkApproved) => new("Your request is approved: {hospital}",
            "Your account at {hospital} is now connected, as you asked.\n\nSign in here: {link}\n\nIf this was not you, contact the hospital at once.\n\nTelephone: {phone}"),
        (MessageChannel.Email, NotificationKind.LinkRefused) => new("Your request: {hospital}",
            "We could not approve the request you made with your account at {hospital}.\n\nSign in to see why, and to ask again: {link}\n\nQuestions? Call {phone}."),
        (MessageChannel.Sms, NotificationKind.AppointmentBooked) => new(null, "{hospital}: you have an appointment on {date} at {time}.\nQuestions: {phone}"),
        (MessageChannel.Sms, NotificationKind.AppointmentMoved) => new(null, "{hospital}: your appointment has changed. It is now on {date} at {time}.\nQuestions: {phone}"),
        (MessageChannel.Sms, NotificationKind.AppointmentCancelled) => new(null, "{hospital}: your appointment on {date} at {time} is cancelled.\nQuestions: {phone}"),
        (MessageChannel.Sms, NotificationKind.AppointmentReminder) => new(null, "{hospital}: reminder of your appointment on {date} at {time}.\nIf you cannot come, call {phone}."),
        _ => throw new ArgumentException("There is no such message.")
    };

    /// <summary>Puts the values in. A line that needs a value the hospital has not given, such as its telephone number, is left out.</summary>
    public static string Fill(string text, IReadOnlyDictionary<string, string?> values)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n')
            .Where(line => Placeholder().Matches(line).All(m => !string.IsNullOrWhiteSpace(values.GetValueOrDefault(m.Groups[1].Value))))
            .Select(line => Placeholder().Replace(line, m => values[m.Groups[1].Value]!).TrimEnd());
        return Gap().Replace(string.Join('\n', lines), "\n\n").Trim();
    }

    /// <summary>Checks the hospital's own words, and returns them tidied.</summary>
    public static MessageText Check(string kind, string channel, string? subject, string? text)
    {
        if (!KindsFor(channel).Contains(kind)) throw new ArgumentException("There is no such message.");
        var email = channel == MessageChannel.Email;
        subject = email ? subject?.Trim() ?? "" : null;
        text = (text ?? "").ReplaceLineEndings("\n").Trim();

        if (subject is "") throw new ArgumentException("Enter a subject.");
        if (subject?.Length > MaxSubject || subject?.Any(char.IsControl) == true) throw new ArgumentException($"The subject must be one line of at most {MaxSubject} characters.");
        var max = email ? MaxEmail : MaxSms;
        if (text.Length > max) throw new ArgumentException($"The text can be at most {max} characters long.");
        if (text.Any(c => char.IsControl(c) && c != '\n')) throw new ArgumentException("The text contains characters that cannot be sent.");

        var known = PlaceholdersFor(kind);
        if (Placeholder().Matches(subject + "\n" + text).FirstOrDefault(m => !known.Contains(m.Groups[1].Value)) is { } unknown)
            throw new ArgumentException($"{unknown.Value} cannot be filled in. Use {string.Join(", ", known.Select(p => $"{{{p}}}"))}.");
        var always = known.Where(p => p is not ("phone" or "link")).ToDictionary(p => p, string? (p) => p);
        if (Fill(text, always).Length == 0 || (email && Fill(subject!, always).Length == 0))
            throw new ArgumentException("Lines with {phone} or {link} are left out while the hospital has none. Add a line without them.");
        return new MessageText(subject, text);
    }

    [GeneratedRegex(@"\{([^{}\s]*)\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex Gap();
}
