using System.ComponentModel.DataAnnotations;
using HospitalMS.Business;
using HospitalMS.Web.Models;

namespace HospitalMS.Tests.UnitTests;

public sealed class AppointmentFormTests
{
    private static readonly DateTime Start = new(2027, 1, 4, 23, 45, 0);

    [Theory]
    [InlineData(30, true)]
    [InlineData(5, true)]
    [InlineData(480, true)]
    [InlineData(4, false)]
    [InlineData(481, false)]
    [InlineData(0, false)]
    [InlineData(-30, false)]
    public void Validate_ChecksTheEndAgainstTheStart(int minutes, bool valid)
    {
        var form = new AppointmentForm { StartsAt = Start, EndsAt = Start.AddMinutes(minutes) };

        Assert.Equal(valid, Validator.TryValidateObject(form, new ValidationContext(form), null, true));
    }

    [Fact]
    public void ToRequest_TurnsStartAndEndIntoADuration()
    {
        var form = new CreateAppointmentForm
        {
            PatientId = Guid.NewGuid(), DoctorUserId = Guid.NewGuid(),
            StartsAt = Start, EndsAt = Start.AddMinutes(45)
        };

        var request = form.ToRequest(HospitalTime.Utc);

        Assert.Equal(Start, request.ScheduledAtUtc);
        Assert.Equal(45, request.DurationMinutes);
    }

    [Fact]
    public void Validate_RequiresAChosenPatientAndDoctor()
    {
        var form = new CreateAppointmentForm { StartsAt = Start, EndsAt = Start.AddMinutes(30), PatientSearch = "Jane" };
        var errors = new List<ValidationResult>();

        Validator.TryValidateObject(form, new ValidationContext(form), errors, true);

        Assert.Equal(["DoctorUserId", "PatientId"], errors.SelectMany(e => e.MemberNames).Order());
    }
}
