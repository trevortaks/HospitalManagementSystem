using HospitalMS.Business.Models;
using HospitalMS.Data.Persistence.Entities;

namespace HospitalMS.Web.Models;

/// <summary>A patient's appointments and the booking form, which keeps what was typed when a booking is refused.</summary>
public sealed class PortalAppointmentsViewModel
{
    private static readonly string[] Finished =
        [AppointmentStatus.Completed, AppointmentStatus.Cancelled, AppointmentStatus.NoShow];

    public PortalAppointmentsViewModel(
        IReadOnlyList<PortalAppointmentResponse> appointments,
        IReadOnlyList<PortalDoctorResponse> doctors,
        BookPortalAppointmentRequest booking,
        bool openBooking)
    {
        var now = DateTime.UtcNow;
        bool IsUpcoming(PortalAppointmentResponse a) =>
            !Finished.Contains(a.Status) && a.ScheduledAtUtc.AddMinutes(a.DurationMinutes) > now;

        Upcoming = [.. appointments.Where(IsUpcoming).OrderBy(a => a.ScheduledAtUtc)];
        Past = [.. appointments.Where(a => !IsUpcoming(a)).OrderByDescending(a => a.ScheduledAtUtc)];
        Doctors = doctors;
        Booking = booking;
        OpenBooking = openBooking;
    }

    public IReadOnlyList<PortalAppointmentResponse> Upcoming { get; }
    public IReadOnlyList<PortalAppointmentResponse> Past { get; }
    public IReadOnlyList<PortalDoctorResponse> Doctors { get; }
    public BookPortalAppointmentRequest Booking { get; }
    public bool OpenBooking { get; }
}

/// <summary>The page of an account without a patient record: its latest request, if any, and the form to send one.</summary>
public sealed record PortalLinkViewModel(MyPatientLinkResponse? Request, SubmitPatientLinkRequest Form);

public sealed record PatientLinksViewModel(
    IReadOnlyList<PatientLinkReviewResponse> Pending,
    IReadOnlyList<PatientLinkReviewResponse> Reviewed);

public sealed record PatientLinkReviewViewModel(PatientLinkReviewResponse Request, PatientPicker Patient);
