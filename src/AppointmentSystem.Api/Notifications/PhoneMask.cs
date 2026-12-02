namespace AppointmentSystem.Api.Notifications;

/// <summary>Phone numbers are personal data: logs only ever contain the masked form (D-54).</summary>
public static class PhoneMask
{
    private const int VisibleDigits = 2;

    /// <summary>Valid numbers have at least 8 digits (E.164 rule, PasswordRules.E164Pattern); shorter ones are hidden fully.</summary>
    private const int MinDigitsToShowAny = 8;

    /// <summary>"+905551234567" → "+**********67". Enough to tell numbers apart in a log, not to call anyone.</summary>
    public static string Mask(string? phoneNumber)
    {
        if (string.IsNullOrEmpty(phoneNumber))
        {
            return "(none)";
        }

        var prefix = phoneNumber.StartsWith('+') ? "+" : "";
        var digits = phoneNumber.Length - prefix.Length;
        if (digits < MinDigitsToShowAny)
        {
            return prefix + new string('*', digits); // too short to show anything safely
        }

        return prefix + new string('*', digits - VisibleDigits) + phoneNumber[^VisibleDigits..];
    }
}
