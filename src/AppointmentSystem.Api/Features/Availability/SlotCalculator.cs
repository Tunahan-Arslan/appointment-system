namespace AppointmentSystem.Api.Features.Availability;

/// <summary>A half-open time interval [StartUtc, EndUtc): the end instant is not part of it.</summary>
public readonly record struct TimeRange(DateTime StartUtc, DateTime EndUtc)
{
    /// <summary>
    /// True if the two intervals share at least one instant.
    /// Back-to-back intervals (10:00–10:30 and 10:30–11:00) do NOT overlap.
    /// </summary>
    public bool Overlaps(TimeRange other) => StartUtc < other.EndUtc && other.StartUtc < EndUtc;
}

/// <summary>One shift in local business time.</summary>
public readonly record struct ShiftHours(TimeOnly Start, TimeOnly End);

/// <summary>
/// Pure functions for availability and booking-time rules. No database, no clock:
/// everything comes in as parameters, so every rule is unit tested.
/// </summary>
public static class SlotCalculator
{
    /// <summary>
    /// Free start times on a local date: every SlotInterval from the shift start, where
    /// [start, start + duration) is inside the shift, in the future and overlaps no busy interval.
    /// </summary>
    public static List<TimeRange> GetFreeSlots(
        DateOnly date,
        IReadOnlyDictionary<DayOfWeek, ShiftHours> week,
        int durationMinutes,
        int intervalMinutes,
        IReadOnlyCollection<TimeRange> busy,
        DateTime nowUtc,
        TimeZoneInfo timeZone)
    {
        var slots = new List<TimeRange>();
        if (!week.TryGetValue(date.DayOfWeek, out var shift))
        {
            return slots; // day off
        }

        var shiftEnd = date.ToDateTime(shift.End);
        for (var localStart = date.ToDateTime(shift.Start);
             localStart.AddMinutes(durationMinutes) <= shiftEnd;
             localStart = localStart.AddMinutes(intervalMinutes))
        {
            if (timeZone.IsInvalidTime(localStart))
            {
                continue; // skipped by a daylight saving change
            }

            var startUtc = TimeZoneInfo.ConvertTimeToUtc(localStart, timeZone);
            var slot = new TimeRange(startUtc, startUtc.AddMinutes(durationMinutes));
            if (slot.StartUtc > nowUtc && !busy.Any(slot.Overlaps))
            {
                slots.Add(slot);
            }
        }

        return slots;
    }

    /// <summary>
    /// Checks the time rules for a new or moved appointment (not overlaps; those need the database).
    /// Returns an error message, or null when the time is acceptable.
    /// </summary>
    public static string? CheckBookingTime(
        TimeRange requested,
        IReadOnlyDictionary<DayOfWeek, ShiftHours> week,
        int intervalMinutes,
        DateTime nowUtc,
        TimeZoneInfo timeZone)
    {
        if (requested.StartUtc <= nowUtc)
        {
            return "The appointment must start in the future.";
        }

        var localStart = ToLocal(requested.StartUtc, timeZone);
        if (!week.TryGetValue(localStart.DayOfWeek, out var shift))
        {
            return $"The staff member does not work on {localStart.DayOfWeek}.";
        }

        if (!FitsInShift(requested, shift, timeZone))
        {
            return $"The appointment must be completely inside the working hours " +
                   $"{shift.Start:HH\\:mm}–{shift.End:HH\\:mm} ({localStart.DayOfWeek}).";
        }

        var offsetFromShiftStart = localStart - localStart.Date.Add(shift.Start.ToTimeSpan());
        if (offsetFromShiftStart.Ticks % TimeSpan.FromMinutes(intervalMinutes).Ticks != 0)
        {
            return $"The start time must be on the {intervalMinutes}-minute grid starting at {shift.Start:HH\\:mm}.";
        }

        return null;
    }

    /// <summary>True if the interval lies completely inside the shift of its local weekday.</summary>
    public static bool FitsInWorkingHours(
        TimeRange range, IReadOnlyDictionary<DayOfWeek, ShiftHours> week, TimeZoneInfo timeZone) =>
        week.TryGetValue(ToLocal(range.StartUtc, timeZone).DayOfWeek, out var shift) &&
        FitsInShift(range, shift, timeZone);

    public static DateTime ToLocal(DateTime utc, TimeZoneInfo timeZone) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), timeZone);

    private static bool FitsInShift(TimeRange range, ShiftHours shift, TimeZoneInfo timeZone)
    {
        var localStart = ToLocal(range.StartUtc, timeZone);
        var localEnd = ToLocal(range.EndUtc, timeZone);
        var day = localStart.Date;
        return localStart >= day.Add(shift.Start.ToTimeSpan()) && localEnd <= day.Add(shift.End.ToTimeSpan());
    }
}
