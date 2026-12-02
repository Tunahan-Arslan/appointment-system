namespace AppointmentSystem.Api.Notifications;

/// <summary>
/// Background service that hands queued messages to the <see cref="INotificationSender"/>, one at a time.
/// It runs outside every request and transaction, so a slow or failing sender cannot hold a database lock or
/// change the result of a booking (D-52). A failed send is logged (masked phone) and the next message is sent.
/// </summary>
public class NotificationDispatcher(
    NotificationQueue queue, INotificationSender sender, ILogger<NotificationDispatcher> logger) : BackgroundService
{
    /// <summary>A hanging sender must not block the queue for ever.</summary>
    public static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var notification in queue.ReadAllAsync(stoppingToken))
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            timeout.CancelAfter(SendTimeout);
            try
            {
                await sender.SendAsync(notification, timeout.Token);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return; // the API is shutting down
            }
            catch (Exception ex)
            {
                // No retry: the appointment itself is saved; the customer still sees it in the app.
                logger.LogWarning(ex,
                    "Notification {Kind} for appointment {AppointmentId} to {Phone} could not be sent.",
                    notification.Kind, notification.AppointmentId, PhoneMask.Mask(notification.PhoneNumber));
            }
        }
    }
}
