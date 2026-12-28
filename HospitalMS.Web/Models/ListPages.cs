using HospitalMS.Business.Models;

namespace HospitalMS.Web.Models;

/// <summary>A page of a long list and what it was narrowed down to.</summary>
public sealed record ListPage<T>(PagedResult<T> Result, ListQuery Query)
{
    public bool Filtered => !string.IsNullOrWhiteSpace(Query.Text) || !string.IsNullOrEmpty(Query.Status);

    public Pager Pager(string one, string many) => new(Result.Page, Result.Pages, Result.PageSize, Result.Total, one, many);

    /// <param name="statuses">Values and what they are called; null for a list without a status.</param>
    public ListFilter Filter(string placeholder, IEnumerable<string>? statuses = null) => new(Query, placeholder, [.. statuses ?? []], Filtered);
}

public sealed record Pager(int Page, int Pages, int PageSize, int Total, string One, string Many)
{
    public int First => Total == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int Last => Math.Min(Page * PageSize, Total);
}

public sealed record ListFilter(ListQuery Query, string Placeholder, IReadOnlyList<string> Statuses, bool Filtered);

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
