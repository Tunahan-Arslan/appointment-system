using System.Collections.Concurrent;
using AppointmentSystem.Api.Notifications;

namespace AppointmentSystem.IntegrationTests.Infrastructure;

/// <summary>
/// Replaces the mock sender in integration tests: records every message the dispatcher hands over and lets a
/// test run its own code for one phone number (throw, wait, inspect the database). Tests use their own random
/// phone numbers, so they never see each other's messages.
/// </summary>
public class RecordingNotificationSender : INotificationSender
{
    private readonly ConcurrentQueue<AppointmentNotification> received = new();
    private readonly ConcurrentDictionary<string, Func<AppointmentNotification, Task>> handlers = new();

    public IReadOnlyCollection<AppointmentNotification> Received => received.ToArray();

    public static string NewPhoneNumber() => $"+90555{Random.Shared.Next(0, 10_000_000):D7}";

    /// <summary>Runs <paramref name="handler"/> when a message for <paramref name="phoneNumber"/> is sent.</summary>
    public void OnSend(string phoneNumber, Func<AppointmentNotification, Task> handler) => handlers[phoneNumber] = handler;

    public async Task SendAsync(AppointmentNotification notification, CancellationToken ct)
    {
        received.Enqueue(notification); // recorded first, so a send that fails is visible too
        if (handlers.TryGetValue(notification.PhoneNumber, out var handler))
        {
            await handler(notification);
        }
    }

    /// <summary>Messages are sent in the background, after the HTTP response; wait until one arrives.</summary>
    public async Task<AppointmentNotification> WaitForAsync(Func<AppointmentNotification, bool> match)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            var found = received.FirstOrDefault(match);
            if (found is not null)
            {
                return found;
            }

            await Task.Delay(20);
        }

        throw new TimeoutException($"No matching notification within 15 s ({received.Count} received in total).");
    }
}
