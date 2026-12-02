using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AppointmentSystem.Api.Data;

/// <summary>
/// Makes sure DateTime values are UTC when written and are marked as UTC when read.
/// </summary>
public class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    toDatabase => toDatabase.Kind == DateTimeKind.Local ? toDatabase.ToUniversalTime() : toDatabase,
    fromDatabase => DateTime.SpecifyKind(fromDatabase, DateTimeKind.Utc));
