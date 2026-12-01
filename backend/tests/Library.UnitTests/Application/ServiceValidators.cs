using FluentValidation;
using Library.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Library.UnitTests.Application;

/// <summary>Resolves the REAL validators (registered by AddApplication) so unit tests exercise actual rules.</summary>
internal sealed class ServiceValidators
{
    private readonly ServiceProvider _provider = new ServiceCollection().AddSingleton(TimeProvider.System).AddApplication().BuildServiceProvider();

    public IValidator<T> Get<T>() => _provider.GetRequiredService<IValidator<T>>();

    public IValidator<Library.Application.Identity.RegisterRequest> Register => Get<Library.Application.Identity.RegisterRequest>();

    public IValidator<Library.Application.Identity.LoginRequest> Login => Get<Library.Application.Identity.LoginRequest>();
}
