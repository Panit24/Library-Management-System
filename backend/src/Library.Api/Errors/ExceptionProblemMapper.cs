using FluentValidation;
using Library.Application.Common.Exceptions;
using Library.Domain.Common;
using Microsoft.AspNetCore.Mvc;

namespace Library.Api.Errors;

/// <summary>
/// Pure mapping from an exception to an RFC 7807 ProblemDetails. Kept separate from the ASP.NET
/// plumbing (<see cref="GlobalExceptionHandler"/>) so the rules can be unit-tested in isolation.
/// </summary>
public static class ExceptionProblemMapper
{
    public static ProblemDetails Map(Exception exception, bool includeExceptionDetails)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception switch
        {
            ValidationException validation => new ValidationProblemDetails(
                validation.Errors
                    .GroupBy(error => error.PropertyName)
                    .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).Distinct().ToArray()))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "One or more validation errors occurred.",
            },

            BadHttpRequestException badRequest => Problem(badRequest.StatusCode, "Bad request.", badRequest.Message),

            AuthenticationFailedException => Problem(StatusCodes.Status401Unauthorized, "Authentication failed.", exception.Message),

            NotFoundException => Problem(StatusCodes.Status404NotFound, "Resource not found.", exception.Message),

            // Business-rule violations (domain) and state conflicts (application) are both 409 Conflict.
            ConflictException or DomainException => Problem(StatusCodes.Status409Conflict, "Conflict.", exception.Message),

            // Unknown failure: never leak internals (stack traces, SQL) outside Development.
            _ => Problem(
                StatusCodes.Status500InternalServerError,
                "An unexpected error occurred.",
                includeExceptionDetails ? exception.ToString() : "Please contact support and quote the traceId."),
        };
    }

    private static ProblemDetails Problem(int status, string title, string detail) =>
        new() { Status = status, Title = title, Detail = detail };
}
