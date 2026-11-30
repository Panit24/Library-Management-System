using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Library.Application;

/// <summary>
/// Registers everything the Business layer owns. Each layer exposes ONE extension method, so the
/// composition root (Program.cs) reads as a table of contents and never needs to know layer internals.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Every AbstractValidator<T> in this assembly becomes injectable as IValidator<T>.
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        // Application services are registered here as they are added (Phase 4+).
        return services;
    }
}
