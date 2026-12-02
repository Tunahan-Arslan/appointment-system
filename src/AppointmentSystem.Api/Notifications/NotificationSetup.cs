namespace AppointmentSystem.Api.Notifications;

public static class NotificationSetup
{
    public static IServiceCollection AddNotifications(this IServiceCollection services)
    {
        services.AddSingleton<NotificationQueue>();
        services.AddScoped<AppointmentNotifier>();
        services.AddHostedService<NotificationDispatcher>();

        // The mock is the default and the only implementation (D-53). Integration tests replace it.
        services.AddSingleton<INotificationSender, LoggingNotificationSender>();
        return services;
    }
}
