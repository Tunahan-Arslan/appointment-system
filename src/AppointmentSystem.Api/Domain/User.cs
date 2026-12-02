namespace AppointmentSystem.Api.Domain;

/// <summary>Anyone who can log in: admin, staff member or customer.</summary>
public class User
{
    public int Id { get; set; }
    public required string FullName { get; set; }

    /// <summary>Stored in lower case so that lookups and the unique index are case-insensitive.</summary>
    public required string Email { get; set; }

    /// <summary>Optional, E.164 format (e.g. +905551234567). Used for notifications.</summary>
    public string? PhoneNumber { get; set; }

    public required string PasswordHash { get; set; }
    public Role Role { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>Set only when <see cref="Role"/> is <see cref="Role.Staff"/>.</summary>
    public StaffMember? StaffProfile { get; set; }
}
