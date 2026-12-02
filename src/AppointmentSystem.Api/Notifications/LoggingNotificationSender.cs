namespace AppointmentSystem.Api.Notifications;

/// <summary>
/// MOCK sender, the default: nothing is sent to WhatsApp or anywhere else. It writes the message that would have
/// been sent to the log, with the phone number masked (D-53, D-54).
/// </summary>
public class LoggingNotificationSender(ILogger<LoggingNotificationSender> logger) : INotificationSender
{
    public Task SendAsync(AppointmentNotification notification, CancellationToken ct)
    {
        logger.LogInformation(
            "[MOCK WhatsApp, not sent] {Kind} for appointment {AppointmentId} to {Phone}: {Text}",
            notification.Kind,
            notification.AppointmentId,
            PhoneMask.Mask(notification.PhoneNumber),
            NotificationText.Render(notification));
        return Task.CompletedTask;
    }
}
