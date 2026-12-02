using AppointmentSystem.Api.Features.Availability;

namespace AppointmentSystem.UnitTests;

public class SlotCalculatorTests
{
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul"); // UTC+3

    // Monday 7 January 2030. Istanbul is UTC+3, so local 09:00 = 06:00 UTC.
    private static readonly DateOnly Monday = new(2030, 1, 7);
    private static readonly DateTime LongBefore = new(2029, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly Dictionary<DayOfWeek, ShiftHours> NineToEleven = new()
    {
        [DayOfWeek.Monday] = new ShiftHours(new TimeOnly(9, 0), new TimeOnly(11, 0)),
    };

    /// <summary>Local Istanbul time on the test Monday, as a UTC instant.</summary>
    private static DateTime Local(int hour, int minute) =>
        new DateTime(2030, 1, 7, hour, minute, 0, DateTimeKind.Utc).AddHours(-3);

    private static TimeRange Range(int h1, int m1, int h2, int m2) => new(Local(h1, m1), Local(h2, m2));

    // ---------- Overlap ----------

    [Theory]
    [InlineData(10, 0, 10, 30, 10, 30, 11, 0, false)] // back to back
    [InlineData(10, 0, 10, 30, 10, 15, 10, 45, true)] // partial
    [InlineData(10, 0, 11, 0, 10, 15, 10, 30, true)]  // contains
    [InlineData(10, 0, 10, 30, 10, 0, 10, 30, true)]  // identical
    [InlineData(10, 0, 10, 30, 11, 0, 11, 30, false)] // apart
    public void Overlap_uses_half_open_intervals(
        int a1, int a2, int a3, int a4, int b1, int b2, int b3, int b4, bool expected)
    {
        var a = Range(a1, a2, a3, a4);
        var b = Range(b1, b2, b3, b4);

        Assert.Equal(expected, a.Overlaps(b));
        Assert.Equal(expected, b.Overlaps(a)); // symmetric
    }

    // ---------- Free slots ----------

    [Fact]
    public void Free_slots_skip_busy_time_and_respect_shift_end()
    {
        // 30-minute service, 15-minute grid, shift 09:00–11:00, busy 10:00–10:30.
        var slots = SlotCalculator.GetFreeSlots(
            Monday, NineToEleven, durationMinutes: 30, intervalMinutes: 15,
            busy: [Range(10, 0, 10, 30)], nowUtc: LongBefore, timeZone: Istanbul);

        // 09:45 (ends 10:15) and 10:15 (starts before 10:30) overlap; 10:45 would end after 11:00.
        Assert.Equal(
            [Local(9, 0), Local(9, 15), Local(9, 30), Local(10, 30)],
            slots.Select(s => s.StartUtc));
        Assert.All(slots, s => Assert.Equal(TimeSpan.FromMinutes(30), s.EndUtc - s.StartUtc));
    }

    [Fact]
    public void Local_nine_oclock_is_six_oclock_utc_in_istanbul()
    {
        var slots = SlotCalculator.GetFreeSlots(Monday, NineToEleven, 30, 15, [], LongBefore, Istanbul);

        Assert.Equal(new DateTime(2030, 1, 7, 6, 0, 0, DateTimeKind.Utc), slots[0].StartUtc);
    }

    [Fact]
    public void Day_off_has_no_slots()
    {
        var tuesday = Monday.AddDays(1);

        Assert.Empty(SlotCalculator.GetFreeSlots(tuesday, NineToEleven, 30, 15, [], LongBefore, Istanbul));
    }

    [Fact]
    public void Slots_in_the_past_are_not_offered()
    {
        var now = Local(10, 0); // it is 10:00 now

        var slots = SlotCalculator.GetFreeSlots(Monday, NineToEleven, 30, 15, [], now, Istanbul);

        Assert.Equal(Local(10, 15), slots[0].StartUtc); // 10:00 itself is not "in the future"
    }

    [Fact]
    public void Service_longer_than_shift_has_no_slots()
    {
        Assert.Empty(SlotCalculator.GetFreeSlots(Monday, NineToEleven, 150, 15, [], LongBefore, Istanbul));
    }

    // ---------- Booking time rules ----------

    [Fact]
    public void Valid_booking_time_has_no_error()
    {
        Assert.Null(SlotCalculator.CheckBookingTime(Range(10, 30, 11, 0), NineToEleven, 15, LongBefore, Istanbul));
    }

    [Fact]
    public void Booking_in_the_past_is_rejected()
    {
        var error = SlotCalculator.CheckBookingTime(Range(9, 0, 9, 30), NineToEleven, 15, Local(9, 0), Istanbul);

        Assert.Contains("future", error);
    }

    [Theory]
    [InlineData(8, 45, 9, 15)]   // starts before the shift
    [InlineData(10, 45, 11, 15)] // ends after the shift
    public void Booking_outside_working_hours_is_rejected(int h1, int m1, int h2, int m2)
    {
        var error = SlotCalculator.CheckBookingTime(Range(h1, m1, h2, m2), NineToEleven, 15, LongBefore, Istanbul);

        Assert.Contains("working hours", error);
    }

    [Fact]
    public void Booking_off_the_grid_is_rejected()
    {
        var error = SlotCalculator.CheckBookingTime(Range(9, 7, 9, 37), NineToEleven, 15, LongBefore, Istanbul);

        Assert.Contains("grid", error);
    }

    [Fact]
    public void Booking_on_a_day_off_is_rejected()
    {
        var tuesday = new TimeRange(Local(10, 0).AddDays(1), Local(10, 30).AddDays(1));

        var error = SlotCalculator.CheckBookingTime(tuesday, NineToEleven, 15, LongBefore, Istanbul);

        Assert.Contains("does not work", error);
    }

    [Fact]
    public void Fits_in_working_hours_checks_the_whole_interval()
    {
        Assert.True(SlotCalculator.FitsInWorkingHours(Range(9, 0, 11, 0), NineToEleven, Istanbul));
        Assert.False(SlotCalculator.FitsInWorkingHours(Range(10, 45, 11, 15), NineToEleven, Istanbul));
    }
}
