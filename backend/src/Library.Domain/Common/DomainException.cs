namespace Library.Domain.Common;

/// <summary>
/// Thrown when an operation would violate a business rule (an invariant of the domain model).
/// The API layer translates it into an HTTP 409 Conflict ProblemDetails response (Phase 3).
/// </summary>
public class DomainException : Exception
{
    public DomainException(string message)
        : base(message)
    {
    }

    public DomainException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public DomainException()
    {
    }
}
