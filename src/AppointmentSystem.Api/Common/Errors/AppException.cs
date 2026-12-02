namespace AppointmentSystem.Api.Common.Errors;

/// <summary>
/// An expected business error (duplicate email, slot taken, ...). Services throw it;
/// <see cref="AppExceptionHandler"/> turns it into a ProblemDetails response with the given status code.
/// Unexpected exceptions are not AppExceptions and become a generic 500.
/// </summary>
public abstract class AppException(int statusCode, string title, string? detail = null) : Exception(detail ?? title)
{
    public int StatusCode { get; } = statusCode;
    public string Title { get; } = title;
    public string? Detail { get; } = detail;
}

/// <summary>400: the request is well-formed but breaks a business rule.</summary>
public class BusinessRuleException(string title, string? detail = null)
    : AppException(StatusCodes.Status400BadRequest, title, detail);

/// <summary>404: the resource does not exist or is not visible to the caller.</summary>
public class NotFoundException(string title, string? detail = null)
    : AppException(StatusCodes.Status404NotFound, title, detail);

/// <summary>409: the request conflicts with the current state (duplicate, slot taken, ...).</summary>
public class ConflictException(string title, string? detail = null)
    : AppException(StatusCodes.Status409Conflict, title, detail);
