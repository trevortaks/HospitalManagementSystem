using HospitalMS.Business.Models;

namespace HospitalMS.Web.Models;

public sealed record AccountListPage(PagedResult<AccountRow> Result, AccountQuery Query)
{
    public bool Filtered => !string.IsNullOrWhiteSpace(Query.Text) || !string.IsNullOrEmpty(Query.Role) || Query.Active is not null;
    public Pager Pager => new(Result.Page, Result.Pages, Result.PageSize, Result.Total, "account", "accounts");
}

/// <param name="ResetLink">Shown once, right after an Admin asked for a link to hand over.</param>
public sealed record AccountPage(AccountDetails Details, PagedResult<AuditEntryResponse> Activity, bool IsMe, string? ResetLink = null, DateTime? ResetLinkUntilUtc = null)
{
    public AccountRow Account => Details.Account;
    public Pager Pager => new(Activity.Page, Activity.Pages, Activity.PageSize, Activity.Total, "entry", "entries");
}

/// <summary>An authenticator app being set up. <paramref name="QrCode"/> is an SVG made here from <paramref name="Secret"/>.</summary>
public sealed record AuthenticatorPage(string Secret, string QrCode, string? Problem = null);
