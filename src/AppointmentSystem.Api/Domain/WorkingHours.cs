namespace AppointmentSystem.Api.Domain;

/// <summary>
/// One continuous shift of a staff member on a weekday, in local business time.
/// A weekday without a row is a day off.
/// </summary>
public class WorkingHours
{
    public int Id { get; set; }
    public int StaffMemberId { get; set; }
    public StaffMember StaffMember { get; set; } = null!;

    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
}
