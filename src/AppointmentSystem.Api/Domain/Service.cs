namespace AppointmentSystem.Api.Domain;

/// <summary>Something the business sells, e.g. "Haircut, 45 minutes, 500 TRY".</summary>
public class Service
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }

    /// <summary>Services are deactivated instead of deleted, because appointments reference them.</summary>
    public bool IsActive { get; set; } = true;

    public List<StaffMemberService> StaffMembers { get; set; } = [];
}
