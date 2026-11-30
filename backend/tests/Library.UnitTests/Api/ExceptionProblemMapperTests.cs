using FluentValidation;
using FluentValidation.Results;
using Library.Api.Errors;
using Library.Application.Common.Exceptions;
using Library.Domain.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Library.UnitTests.Api;

public class ExceptionProblemMapperTests
{
    [Fact]
    public void Validation_exception_maps_to_400_with_errors_grouped_by_property()
    {
        var exception = new ValidationException(
        [
            new ValidationFailure("Title", "Title is required."),
            new ValidationFailure("Isbn", "ISBN is invalid."),
            new ValidationFailure("Isbn", "ISBN is too long."),
        ]);

        var problem = ExceptionProblemMapper.Map(exception, includeExceptionDetails: false)
            .ShouldBeOfType<ValidationProblemDetails>();

        problem.Status.ShouldBe(StatusCodes.Status400BadRequest);
        problem.Errors["Title"].ShouldBe(["Title is required."]);
        problem.Errors["Isbn"].Length.ShouldBe(2);
    }

    [Fact]
    public void Not_found_maps_to_404() =>
        ExceptionProblemMapper.Map(new NotFoundException("Book", 42), false).Status.ShouldBe(StatusCodes.Status404NotFound);

    [Fact]
    public void Conflict_maps_to_409() =>
        ExceptionProblemMapper.Map(new ConflictException("Duplicate ISBN."), false).Status.ShouldBe(StatusCodes.Status409Conflict);

    [Fact]
    public void Domain_rule_violation_maps_to_409_with_message()
    {
        var problem = ExceptionProblemMapper.Map(new DomainException("Copy is not available."), false);

        problem.Status.ShouldBe(StatusCodes.Status409Conflict);
        problem.Detail.ShouldBe("Copy is not available.");
    }

    [Fact]
    public void Unknown_exception_maps_to_500_and_hides_details_outside_development()
    {
        var problem = ExceptionProblemMapper.Map(new InvalidOperationException("password=secret"), includeExceptionDetails: false);

        problem.Status.ShouldBe(StatusCodes.Status500InternalServerError);
        problem.Detail.ShouldNotBeNull().ShouldNotContain("secret");
    }

    [Fact]
    public void Unknown_exception_includes_details_in_development() =>
        ExceptionProblemMapper.Map(new InvalidOperationException("boom"), includeExceptionDetails: true)
            .Detail.ShouldNotBeNull().ShouldContain("boom");
}
