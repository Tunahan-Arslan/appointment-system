namespace AppointmentSystem.Api.Features.Staff;

/// <summary>
/// Pure validation of a weekly schedule (no database), so it can be unit tested.
/// The model is one continuous shift per weekday, so two entries for the same day would always
/// overlap or duplicate each other; both are rejected.
/// </summary>
public static class WorkingHoursValidator
{
    public const int MinuteStep = 5;

    /// <returns>A list of human-readable problems; empty when the schedule is valid.</returns>
    public static List<string> Validate(IReadOnlyCollection<WorkingDayRequest> days)
    {
        var errors = new List<string>();

        foreach (var day in days)
        {
            if (!Enum.IsDefined(day.DayOfWeek))
            {
                errors.Add($"'{(int)day.DayOfWeek}' is not a valid day of week.");
                continue;
            }

            if (day.EndTime <= day.StartTime)
            {
                errors.Add($"{day.DayOfWeek}: end time {day.EndTime:HH\\:mm} must be after start time {day.StartTime:HH\\:mm}.");
            }

            if (!IsOnStep(day.StartTime) || !IsOnStep(day.EndTime))
            {
                errors.Add($"{day.DayOfWeek}: times must be whole minutes in steps of {MinuteStep} (e.g. 09:00, 09:05).");
            }
        }

        foreach (var group in days.GroupBy(d => d.DayOfWeek).Where(g => g.Count() > 1))
        {
            errors.Add($"{group.Key}: only one shift per day is allowed; " +
                       $"{group.Count()} entries were sent and they would overlap.");
        }

        return errors;
    }

    private static bool IsOnStep(TimeOnly time) =>
        time.Second == 0 && time.Millisecond == 0 && time.Minute % MinuteStep == 0;
}
