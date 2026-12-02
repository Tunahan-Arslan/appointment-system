using System.Threading.Channels;

namespace AppointmentSystem.Api.Notifications;

/// <summary>
/// In-memory queue between the requests (writers) and <see cref="NotificationDispatcher"/> (the only reader).
/// Writing never waits: a request must not slow down because of notifications (D-52).
/// Messages still in the queue are lost when the API stops; accepted for notifications (see D-52).
/// </summary>
public class NotificationQueue
{
    public const int Capacity = 1000;

    private readonly Channel<AppointmentNotification> channel = Channel.CreateBounded<AppointmentNotification>(
        new BoundedChannelOptions(Capacity) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });

    /// <summary>False if the queue is full (the sender is far behind); the caller logs and drops the message.</summary>
    public bool TryEnqueue(AppointmentNotification notification) => channel.Writer.TryWrite(notification);

    public IAsyncEnumerable<AppointmentNotification> ReadAllAsync(CancellationToken ct) => channel.Reader.ReadAllAsync(ct);
}
