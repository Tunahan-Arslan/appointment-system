using AppointmentSystem.Api.Data;
using AppointmentSystem.Api.Features.Appointments;
using Microsoft.EntityFrameworkCore;

namespace AppointmentSystem.Api.Notifications;

/// <summary>
/// Called by <see cref="AppointmentService"/> after a booking, reschedule or cancel has been committed.
/// Puts a message for the customer into the queue; it never sends, never waits for a send and never throws for
/// expected problems: a missing phone number or a full queue only skips the message (D-52).
/// </summary>
public class AppointmentNotifier(AppDbContext db, NotificationQueue queue, ILogger<AppointmentNotifier> logger)
{
    public async Task NotifyAsync(
        AppointmentNotificationKind kind, AppointmentResponse appointment, DateTimeOffset? previousStart, CancellationToken ct)
    {
        // Guard against a future code change that calls this inside the booking transaction: the message could
        // then describe an appointment that is rolled back, while the locks are still held.
        if (db.Database.CurrentTransaction is not null)
        {
            throw new InvalidOperationException("Notifications must be queued after the transaction has been committed.");
        }

        try
        {
            var phone = await db.Users.AsNoTracking()
                .Where(u => u.Id == appointment.CustomerId)
                .Select(u => u.PhoneNumber)
                .SingleOrDefaultAsync(ct);

            if (string.IsNullOrWhiteSpace(phone))
            {
                logger.LogDebug("No notification for appointment {AppointmentId}: the customer has no phone number.",
                    appointment.Id);
                return;
            }

            var notification = new AppointmentNotification(
                kind, appointment.Id, phone, appointment.CustomerName, appointment.ServiceName, appointment.StaffName,
                appointment.Start, previousStart);

            if (!queue.TryEnqueue(notification))
            {
                logger.LogWarning("Notification queue is full; {Kind} for appointment {AppointmentId} was dropped.",
                    kind, appointment.Id);
            }
        }
        catch (Exception ex)
        {
            // The appointment change is already committed; a notification problem must not turn it into an error.
            logger.LogWarning(ex, "Notification {Kind} for appointment {AppointmentId} could not be queued.",
                kind, appointment.Id);
        }
    }
}
