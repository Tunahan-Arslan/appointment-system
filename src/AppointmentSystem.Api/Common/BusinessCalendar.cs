using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace AppointmentSystem.Api.Common;

/// <summary>Business-wide time settings (appsettings.json section "Business").</summary>
public class BusinessOptions
{
    public const string SectionName = "Business";

    /// <summary>IANA or Windows time zone id. Working hours are interpreted in this zone.</summary>
    [Required]
    public string TimeZone { get; set; } = "Europe/Istanbul";

    /// <summary>Bookable start times are shift start + n × this value.</summary>
    [Range(5, 60)]
    public int SlotIntervalMinutes { get; set; } = 15;
}

/// <summary>Gives access to the business time zone and converts UTC instants to local time.</summary>
public class BusinessCalendar(IOptions<BusinessOptions> options)
{
    public TimeZoneInfo TimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);
    public int SlotIntervalMinutes { get; } = options.Value.SlotIntervalMinutes;

    /// <summary>
    /// IANA id (e.g. "Europe/Istanbul") for clients: browsers understand IANA ids, not Windows ids
    /// such as "Turkey Standard Time".
    /// </summary>
    public string IanaTimeZoneId => TimeZone.HasIanaId
        ? TimeZone.Id
        : TimeZoneInfo.TryConvertWindowsIdToIanaId(TimeZone.Id, out var iana) ? iana : TimeZone.Id;

    /// <summary>A UTC instant shown with the business time zone's offset, e.g. 2030-01-07T10:00:00+03:00.</summary>
    public DateTimeOffset ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTime(new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)), TimeZone);

    public static IServiceCollection AddBusinessCalendar(IServiceCollection services)
    {
        services.AddOptions<BusinessOptions>().BindConfiguration(BusinessOptions.SectionName)
            .ValidateDataAnnotations()
            .Validate(o => TimeZoneInfo.TryFindSystemTimeZoneById(o.TimeZone, out _),
                "Business:TimeZone is not a known time zone id.")
            .Validate(o => o.SlotIntervalMinutes % 5 == 0, "Business:SlotIntervalMinutes must be a multiple of 5.")
            .ValidateOnStart();
        return services.AddSingleton<BusinessCalendar>();
    }
}
