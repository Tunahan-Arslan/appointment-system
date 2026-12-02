namespace AppointmentSystem.Api.Notifications;

/// <summary>
/// Sends one message to one customer. Business code never calls this directly: messages go through
/// <see cref="AppointmentNotifier"/> and <see cref="NotificationQueue"/>, and <see cref="NotificationDispatcher"/>
/// calls the sender after the database work is finished (D-52).
///
/// The only implementation is <see cref="LoggingNotificationSender"/> (mock, sends nothing). A real one must use
/// the official WhatsApp Business Platform (Cloud API) with pre-approved message templates; its access token
/// would come from user-secrets / environment variables, never from the repository (D-53).
/// Implementations may throw; the dispatcher logs the error and continues.
/// </summary>
public interface INotificationSender
{
    Task SendAsync(AppointmentNotification notification, CancellationToken ct);
}
