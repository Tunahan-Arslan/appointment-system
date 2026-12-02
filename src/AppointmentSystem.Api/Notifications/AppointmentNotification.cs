namespace AppointmentSystem.Api.Notifications;

public enum AppointmentNotificationKind
{
    Booked,
    Rescheduled,
    Cancelled,
}

/// <summary>
/// One message to a customer about their appointment. Times are in business time (with offset).
/// The data is complete on its own, so a sender never has to read the database.
/// </summary>
public record AppointmentNotification(
    AppointmentNotificationKind Kind,
    int AppointmentId,
    string PhoneNumber,
    string CustomerName,
    string ServiceName,
    string StaffName,
    DateTimeOffset Start,
    DateTimeOffset? PreviousStart = null);
