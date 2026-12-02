using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AppointmentSystem.Api.Common;

public static class DbUpdateExceptionExtensions
{
    /// <summary>SQL Server error 2601 / 2627: a unique index or unique constraint was violated.</summary>
    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
