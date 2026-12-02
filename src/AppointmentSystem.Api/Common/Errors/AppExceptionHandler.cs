using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace AppointmentSystem.Api.Common.Errors;

/// <summary>
/// Maps <see cref="AppException"/> to its status code, and transient database errors
/// (deadlock victim, timeout) to 503 + Retry-After. Everything else stays a generic 500.
/// </summary>
public class AppExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<AppExceptionHandler> logger)
    : IExceptionHandler
{
    /// <summary>
    /// 1205: chosen as deadlock victim. -2: command timeout (e.g. waited too long for a lock).
    /// 1222: lock request timeout. In all cases SQL Server has rolled the statement or transaction back,
    /// nothing was saved, and the same request can safely be sent again.
    /// </summary>
    private static readonly int[] TransientSqlErrors = [1205, -2, 1222];

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ProblemDetails problem;

        if (exception is AppException appException)
        {
            problem = new ProblemDetails
            {
                Status = appException.StatusCode,
                Title = appException.Title,
                Detail = appException.Detail,
            };
        }
        else if (FindTransientSqlError(exception) is { } sqlError)
        {
            logger.LogWarning(exception, "Transient database error {Number}; returning 503.", sqlError.Number);
            httpContext.Response.Headers.RetryAfter = "1";
            problem = new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "The system is busy. Please try again.",
                Detail = "The request was not completed and nothing was saved.",
            };
        }
        else
        {
            return false; // Let the default handler produce a generic 500 without internal details.
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problem,
        });
    }

    private static SqlException? FindTransientSqlError(Exception exception)
    {
        // EF may wrap the SqlException (DbUpdateException, InvalidOperationException), so walk the chain.
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sql && TransientSqlErrors.Contains(sql.Number))
            {
                return sql;
            }
        }

        return null;
    }
}
