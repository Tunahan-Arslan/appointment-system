namespace AppointmentSystem.Api.Domain;

/// <summary>Each user has exactly one role. Stored as tinyint.</summary>
public enum Role : byte
{
    Admin = 1,
    Staff = 2,
    Customer = 3,
}
