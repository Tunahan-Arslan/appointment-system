using AppointmentSystem.Api.Features.Staff;

namespace AppointmentSystem.UnitTests;

public class WorkingHoursValidatorTests
{
    private static WorkingDayRequest Day(DayOfWeek day, int startHour, int startMinute, int endHour, int endMinute) =>
        new(day, new TimeOnly(startHour, startMinute), new TimeOnly(endHour, endMinute));

    [Fact]
    public void Valid_week_has_no_errors()
    {
        var errors = WorkingHoursValidator.Validate(
        [
            Day(DayOfWeek.Monday, 9, 0, 18, 0),
            Day(DayOfWeek.Tuesday, 9, 30, 17, 45),
            Day(DayOfWeek.Saturday, 10, 0, 14, 0),
        ]);

        Assert.Empty(errors);
    }

    [Fact]
    public void Empty_week_is_valid_and_means_no_working_days()
    {
        Assert.Empty(WorkingHoursValidator.Validate([]));
    }

    [Fact]
    public void Two_entries_for_the_same_day_are_rejected()
    {
        var errors = WorkingHoursValidator.Validate(
        [
            Day(DayOfWeek.Monday, 9, 0, 12, 0),
            Day(DayOfWeek.Monday, 13, 0, 18, 0), // not even overlapping: still one shift per day
        ]);

        Assert.Single(errors);
        Assert.Contains("Monday", errors[0]);
    }

    [Theory]
    [InlineData(18, 0, 9, 0)]   // end before start
    [InlineData(9, 0, 9, 0)]    // zero length
    public void End_must_be_after_start(int sh, int sm, int eh, int em)
    {
        var errors = WorkingHoursValidator.Validate([Day(DayOfWeek.Monday, sh, sm, eh, em)]);

        Assert.Single(errors);
    }

    [Fact]
    public void Times_must_be_on_five_minute_steps()
    {
        var errors = WorkingHoursValidator.Validate([Day(DayOfWeek.Monday, 9, 7, 18, 0)]);

        Assert.Single(errors);
    }

    [Fact]
    public void Undefined_day_number_is_rejected()
    {
        var errors = WorkingHoursValidator.Validate([Day((DayOfWeek)9, 9, 0, 18, 0)]);

        Assert.Single(errors);
    }
}
