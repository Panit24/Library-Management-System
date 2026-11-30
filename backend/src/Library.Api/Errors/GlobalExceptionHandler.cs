using Microsoft.AspNetCore.Diagnostics;

namespace Library.Api.Errors;

/// <summary>
/// Centralized exception handling (.NET 8 <see cref="IExceptionHandler"/>). Controllers and services
/// simply throw; this is the ONE place that turns exceptions into HTTP responses and logs them.
/// </summary>
public sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    IHostEnvironment environment,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = ExceptionProblemMapper.Map(exception, includeExceptionDetails: environment.IsDevelopment());
        var status = problem.Status ?? StatusCodes.Status500InternalServerError;

        if (status >= StatusCodes.Status500InternalServerError)
        {
            LogUnhandled(logger, exception, httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            // Expected outcomes (404, 409, 400): no stack trace, lower level, still searchable.
            LogHandled(logger, status, exception.GetType().Name, exception.Message);
        }

        httpContext.Response.StatusCode = status;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception while processing {Method} {Path}")]
    private static partial void LogUnhandled(ILogger logger, Exception exception, string method, string path);

    [LoggerMessage(Level = LogLevel.Information, Message = "Request failed with {StatusCode}: {ExceptionType} - {Reason}")]
    private static partial void LogHandled(ILogger logger, int statusCode, string exceptionType, string reason);
}
