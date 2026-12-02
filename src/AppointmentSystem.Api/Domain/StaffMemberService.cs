namespace AppointmentSystem.Api.Domain;

/// <summary>Join entity: which staff member can perform which service.</summary>
public class StaffMemberService
{
    public int StaffMemberId { get; set; }
    public StaffMember StaffMember { get; set; } = null!;

    public int ServiceId { get; set; }
    public Service Service { get; set; } = null!;
}
