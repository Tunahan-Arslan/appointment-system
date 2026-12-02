namespace AppointmentSystem.Api.Notifications;

/// <summary>
/// Turkish message texts (the customers' language). Month and day names are written out here instead of
/// using CultureInfo("tr-TR"), so the text is the same on every server, also one without culture data.
/// </summary>
public static class NotificationText
{
    private static readonly string[] Months =
        ["Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"];

    // Indexed by DayOfWeek (Sunday = 0).
    private static readonly string[] Days = ["Pazar", "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi"];

    public static string Render(AppointmentNotification n) => n.Kind switch
    {
        AppointmentNotificationKind.Booked =>
            $"Merhaba {n.CustomerName}, randevunuz oluşturuldu: {n.ServiceName}, {n.StaffName}, {Format(n.Start)}.",
        AppointmentNotificationKind.Rescheduled =>
            $"Merhaba {n.CustomerName}, randevunuz ertelendi: {n.ServiceName}, {n.StaffName}, {Format(n.Start)}" +
            (n.PreviousStart is { } previous ? $" (önceki saat: {Format(previous)})." : "."),
        AppointmentNotificationKind.Cancelled =>
            $"Merhaba {n.CustomerName}, {Format(n.Start)} tarihindeki {n.ServiceName} randevunuz iptal edildi.",
        _ => throw new ArgumentOutOfRangeException(nameof(n), n.Kind, "Unknown notification kind."),
    };

    /// <summary>"10 Aralık 2026 Perşembe 10:00", in the time of the given value (business time).</summary>
    public static string Format(DateTimeOffset time) =>
        $"{time.Day} {Months[time.Month - 1]} {time.Year} {Days[(int)time.DayOfWeek]} {time:HH\\:mm}";
}
