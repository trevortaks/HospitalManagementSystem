using HospitalMS.Business.Models;

namespace HospitalMS.Web.Models;

/// <summary>A page of a long list and what it was narrowed down to.</summary>
public sealed record ListPage<T>(PagedResult<T> Result, ListQuery Query)
{
    public bool Filtered => !string.IsNullOrWhiteSpace(Query.Text) || !string.IsNullOrEmpty(Query.Status);

    public Pager Pager(string one, string many) => new(Result.Page, Result.Pages, Result.PageSize, Result.Total, one, many);

    /// <param name="statuses">Values and what they are called; null for a list without a status.</param>
    /// <param name="choices">What else the list can be limited to.</param>
    public ListFilter Filter(string placeholder, IEnumerable<string>? statuses = null, params ListChoice[] choices) => new(Query, placeholder, [.. statuses ?? []], Filtered, choices);
}

public sealed record Pager(int Page, int Pages, int PageSize, int Total, string One, string Many)
{
    public int First => Total == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int Last => Math.Min(Page * PageSize, Total);
}

public sealed record ListFilter(ListQuery Query, string Placeholder, IReadOnlyList<string> Statuses, bool Filtered, IReadOnlyList<ListChoice> Choices);

/// <summary>A choice above a list besides the status; <paramref name="Name"/> is the value in the address, and <paramref name="All"/> stands for no limit.</summary>
public sealed record ListChoice(string Name, string Label, string All, IReadOnlyList<(string Value, string Text)> Options);

/// <summary>A search box that puts the id of the chosen record into the form (see wwwroot/js/search-pick.js).</summary>
/// <param name="Name">The form field, for example "SupplierId".</param>
/// <param name="Required">What to say when nothing was chosen; null when that is allowed.</param>
/// <param name="MinLength">How many letters it takes to search; 0 offers the first records at once.</param>
public sealed record SearchPick(string Name, string Url, string Placeholder, string Results, Guid? Id = null, string? Label = null, string? Required = null, int MinLength = 0)
{
    /// <summary>The visible input, for its label.</summary>
    public static string InputId(string name) => $"{name[..^2]}Search";
}

/// <summary>The latest records of one part of a patient's record; <paramref name="Data"/> is a page of them.</summary>
public sealed record PatientRecords(Guid PatientId, string Part, object Data);

/// <summary>What stands at the top of a printed document.</summary>
/// <summary>Who a document is from: the hospital now, or as it was when the document was issued.</summary>
public sealed record DocumentBrand(HospitalIdentity Hospital, string Title);

public sealed record DocumentHead(string Title, string PatientName, string PatientMrn, DateTime? DateOfBirth);

/// <summary>What the audit log is narrowed to; the dates are days in the hospital.</summary>
public sealed record AuditFilter(string? EntityType = null, string? Action = null, string? User = null, DateOnly? From = null, DateOnly? To = null);

public sealed record AuditPage(PagedResult<AuditEntryResponse> Result, AuditFilter Filter)
{
    public Pager Pager => new(Result.Page, Result.Pages, Result.PageSize, Result.Total, "entry", "entries");
}
