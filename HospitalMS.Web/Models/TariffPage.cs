using HospitalMS.Business.Models;

namespace HospitalMS.Web.Models;

public sealed record TariffPage(TariffScheduleResponse Schedule, ListPage<TariffItemResponse> Items);
