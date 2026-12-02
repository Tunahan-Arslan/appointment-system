namespace AppointmentSystem.Api.Domain;

/// <summary>Only <see cref="Scheduled"/> appointments block a time slot.</summary>
public enum AppointmentStatus : byte
{
    Scheduled = 1,
    Cancelled = 2,
}
