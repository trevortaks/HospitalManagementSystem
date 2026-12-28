using HospitalMS.Business.Models;

namespace HospitalMS.Web.Models;

/// <summary>
/// The encounter an order belongs to, for <c>Shared/_EncounterPicker</c>: already chosen
/// (<paramref name="Selected"/>), or to be picked from <paramref name="OpenEncounters"/>.
/// </summary>
public sealed record EncounterPicker(
    EncounterResponse? Selected,
    IReadOnlyList<EncounterResponse> OpenEncounters,
    string? Notice = null);
