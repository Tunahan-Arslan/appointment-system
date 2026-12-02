namespace AppointmentSystem.Api.Domain;

/// <summary>
/// A booked time interval [StartUtc, EndUtc). EndUtc and Price are snapshots taken from the
/// service at booking time, so later changes to the service do not affect this appointment.
/// </summary>
public class Appointment
{
    public int Id { get; set; }

    public int CustomerId { get; set; }
    public User Customer { get; set; } = null!;

    public int StaffMemberId { get; set; }
    public StaffMember StaffMember { get; set; } = null!;

    public int ServiceId { get; set; }
    public Service Service { get; set; } = null!;

    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    public decimal Price { get; set; }

    public AppointmentStatus Status { get; set; } = AppointmentStatus.Scheduled;
    public string? Notes { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }

    /// <summary>SQL Server rowversion, used for optimistic concurrency on edits.</summary>
    public byte[] RowVersion { get; set; } = null!;
}
