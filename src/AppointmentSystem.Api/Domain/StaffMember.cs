namespace AppointmentSystem.Api.Domain;

/// <summary>
/// Staff-specific data, one-to-one with a <see cref="User"/> whose role is Staff.
/// This row is also locked while booking, to serialise bookings per staff member.
/// </summary>
public class StaffMember
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;

    public string? Title { get; set; }
    public bool IsActive { get; set; } = true;

    public List<StaffMemberService> Services { get; set; } = [];
    public List<WorkingHours> WorkingHours { get; set; } = [];
}
