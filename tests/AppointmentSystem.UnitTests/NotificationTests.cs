using System.Collections.Concurrent;
using AppointmentSystem.Api.Notifications;
using Microsoft.Extensions.Logging;

namespace AppointmentSystem.UnitTests;

public class NotificationTests
{
    private const string Phone = "+905551234567";

    private static readonly DateTimeOffset Thursday10 = new(2026, 12, 10, 10, 0, 0, TimeSpan.FromHours(3));

    private static AppointmentNotification Notification(
        AppointmentNotificationKind kind = AppointmentNotificationKind.Booked, int id = 1, DateTimeOffset? previous = null) =>
        new(kind, id, Phone, "Ayşe Yılmaz", "Saç kesimi", "Ali Kaya", Thursday10, previous);

    [Theory]
    [InlineData("+905551234567", "+**********67")]
    [InlineData("05551234567", "*********67")]
    [InlineData("+90555", "+*****")] // too short: nothing shown
    [InlineData(null, "(none)")]
    [InlineData("", "(none)")]
    public void Phone_numbers_are_masked_except_the_last_two_digits(string? phone, string expected)
    {
        Assert.Equal(expected, PhoneMask.Mask(phone));
    }

    [Fact]
    public void Booked_text_is_turkish_with_the_business_time()
    {
        var text = NotificationText.Render(Notification());

        Assert.Equal("Merhaba Ayşe Yılmaz, randevunuz oluşturuldu: Saç kesimi, Ali Kaya, 10 Aralık 2026 Perşembe 10:00.", text);
    }

    [Fact]
    public void Rescheduled_text_also_shows_the_previous_time()
    {
        var previous = new DateTimeOffset(2026, 12, 7, 9, 30, 0, TimeSpan.FromHours(3));

        var text = NotificationText.Render(Notification(AppointmentNotificationKind.Rescheduled, previous: previous));

        Assert.Equal(
            "Merhaba Ayşe Yılmaz, randevunuz ertelendi: Saç kesimi, Ali Kaya, 10 Aralık 2026 Perşembe 10:00 " +
            "(önceki saat: 7 Aralık 2026 Pazartesi 09:30).", text);
    }

    [Fact]
    public void Cancelled_text_names_the_time_and_service()
    {
        var text = NotificationText.Render(Notification(AppointmentNotificationKind.Cancelled));

        Assert.Equal("Merhaba Ayşe Yılmaz, 10 Aralık 2026 Perşembe 10:00 tarihindeki Saç kesimi randevunuz iptal edildi.", text);
    }

    [Fact]
    public async Task Mock_sender_only_logs_and_never_writes_the_full_phone_number()
    {
        var logger = new ListLogger<LoggingNotificationSender>();

        await new LoggingNotificationSender(logger).SendAsync(Notification(), CancellationToken.None);

        var entry = Assert.Single(logger.Entries);
        Assert.Contains("MOCK", entry.Message);
        Assert.Contains("+**********67", entry.Message);
        Assert.Contains("randevunuz oluşturuldu", entry.Message);
        Assert.DoesNotContain(Phone, entry.Message);
    }

    [Fact]
    public async Task Dispatcher_logs_a_failed_send_with_masked_phone_and_continues_with_the_next_message()
    {
        var queue = new NotificationQueue();
        var sender = new FailFirstSender();
        var logger = new ListLogger<NotificationDispatcher>();
        var dispatcher = new NotificationDispatcher(queue, sender, logger);
        await dispatcher.StartAsync(CancellationToken.None);

        queue.TryEnqueue(Notification(id: 1));
        queue.TryEnqueue(Notification(id: 2));
        var delivered = await sender.Delivered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await dispatcher.StopAsync(CancellationToken.None);

        Assert.Equal(2, delivered.AppointmentId);
        var warning = Assert.Single(logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains("appointment 1", warning.Message);
        Assert.Contains("+**********67", warning.Message);
        Assert.DoesNotContain(Phone, warning.Message);
        Assert.IsType<HttpRequestException>(warning.Exception);
    }

    [Fact]
    public void A_full_queue_refuses_instead_of_blocking_the_request()
    {
        var queue = new NotificationQueue();
        for (var i = 0; i < NotificationQueue.Capacity; i++)
        {
            Assert.True(queue.TryEnqueue(Notification(id: i)));
        }

        Assert.False(queue.TryEnqueue(Notification(id: -1)));
    }

    private class FailFirstSender : INotificationSender
    {
        private int calls;

        public TaskCompletionSource<AppointmentNotification> Delivered { get; } = new();

        public Task SendAsync(AppointmentNotification notification, CancellationToken ct)
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                throw new HttpRequestException("WhatsApp is not reachable.");
            }

            Delivered.TrySetResult(notification);
            return Task.CompletedTask;
        }
    }

    private class ListLogger<T> : ILogger<T>
    {
        public ConcurrentQueue<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Enqueue((logLevel, formatter(state, exception), exception));
    }
}
