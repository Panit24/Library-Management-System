using FluentValidation;
using FluentValidation.Results;

namespace Library.Application.Common.Validation;

/// <summary>Raises a 400 for a single field (e.g. "PublisherId: publisher 99 does not exist").</summary>
public static class ValidationFailures
{
    public static ValidationException For(string propertyName, string message) =>
        new([new ValidationFailure(propertyName, message)]);
}
