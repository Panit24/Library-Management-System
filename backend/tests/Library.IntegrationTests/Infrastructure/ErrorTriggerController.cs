using FluentValidation;
using FluentValidation.Results;
using Library.Application.Common.Exceptions;
using Library.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Library.IntegrationTests.Infrastructure;

/// <summary>Test-only endpoints that throw, to prove the REAL pipeline turns exceptions into ProblemDetails.</summary>
[ApiController]
[AllowAnonymous]
[Route("test-only/errors")]
public sealed class ErrorTriggerController : ControllerBase
{
    [HttpGet("not-found")]
    public IActionResult NotFoundError() => throw new NotFoundException("Book", 42);

    [HttpGet("conflict")]
    public IActionResult ConflictError() => throw new ConflictException("A book with this ISBN already exists.");

    [HttpGet("domain")]
    public IActionResult DomainError() => throw new DomainException("Copy LIB-1 is not available for borrowing.");

    [HttpGet("validation")]
    public IActionResult ValidationError() =>
        throw new ValidationException([new ValidationFailure("Title", "Title is required.")]);

    [HttpGet("crash")]
    public IActionResult Crash() => throw new InvalidOperationException("Host=db;Password=super-secret");
}
