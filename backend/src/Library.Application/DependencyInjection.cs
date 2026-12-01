using FluentValidation;
using Library.Application.Catalog;
using Library.Application.Identity;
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

        // Scoped = one instance per HTTP request, sharing that request's DbContext / unit of work.
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IAuthorService, AuthorService>();
        services.AddScoped<IPublisherService, PublisherService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IShelfService, ShelfService>();
        services.AddScoped<IBookService, BookService>();

        return services;
    }
}
