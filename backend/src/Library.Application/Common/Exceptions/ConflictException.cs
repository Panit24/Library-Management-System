namespace Library.Application.Common.Exceptions;

/// <summary>
/// The request is valid but conflicts with the current state (duplicate ISBN, copy already on loan,
/// concurrent update...). Mapped to HTTP 409.
/// </summary>
public sealed class ConflictException : Exception
{
    public ConflictException(string message)
        : base(message)
    {
    }

    public ConflictException()
    {
    }

    public ConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
