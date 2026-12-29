using HospitalMS.Business.Models;

namespace HospitalMS.Web.Models;

/// <summary>What the bell shows: the work that waits for the role, and apart from it what happened to this person.</summary>
/// <param name="Work">Null for people without a list of work.</param>
public sealed record BellPage(IReadOnlyList<AttentionItem>? Work, NotificationsResponse Mine);

/// <param name="LoadedAtUtc">What came later stays unread when everything on the page is marked as read.</param>
public sealed record NotificationsPage(NotificationsResponse List, bool UnreadOnly, DateTime LoadedAtUtc)
{
    public Pager Pager => new(List.Page.Page, List.Page.Pages, List.Page.PageSize, List.Page.Total, "notification", "notifications");
}

public sealed class MessageChoicesForm
{
    public List<string> Email { get; set; } = [];
    public List<string> Sms { get; set; } = [];
    public int ReminderHours { get; set; }

    public MessageChoices ToChoices() => new(Email, Sms, ReminderHours);
}

public sealed record MessageSettingsPage(MessageSettingsResponse Saved, MessageChoices Form, string? Error, MessageTemplateForm? Template, string? TemplateError);

/// <summary>The hospital's own words for one message, as they were typed.</summary>
public sealed record MessageTemplateForm(string Channel, string Kind, string? Subject, string? Text, string? PreviousSubject, string? PreviousText);
