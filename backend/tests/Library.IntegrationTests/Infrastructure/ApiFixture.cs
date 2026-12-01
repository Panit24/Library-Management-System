using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Library.Application.Identity;
using Library.Domain.Identity;
using Library.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Library.IntegrationTests.Infrastructure;

public sealed record TestUser(long Id, string Email, string Password, string Role);

/// <summary>One database + one in-memory API shared by every test in the "Api" collection, plus helpers.</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public const string DefaultPassword = "Passw0rd!";

    /// <summary>Same JSON conventions as the API (camelCase, enums as strings).</summary>
    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public PostgresDatabase Database { get; } = new();

    public LibraryApiFactory Factory { get; private set; } = null!;


    public async Task InitializeAsync()
    {
        await Database.InitializeAsync();
        Factory = new LibraryApiFactory(Database.ConnectionString);
    }

    public HttpClient CreateClient() => Factory.CreateClient();

    /// <summary>Creates a user directly in the database (any role, incl. Admin which can't self-register).</summary>
    public async Task<TestUser> CreateUserAsync(string role, bool isActive = true)
    {
        var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@test.local";
        using var scope = Factory.Services.CreateScope();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();

        var user = new User(email, hasher.Hash(DefaultPassword), "Test", role, RoleNames.ToId(role));
        if (!isActive)
        {
            user.Deactivate();
        }

        db.Users.Add(user);
        await db.SaveChangesAsync();
        return new TestUser(user.Id, email, DefaultPassword, role);
    }

    /// <summary>Logs in through the real API and returns a client that sends the Bearer token.</summary>
    public async Task<HttpClient> CreateClientForAsync(TestUser user)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = user.Email, password = user.Password });
        response.EnsureSuccessStatusCode();
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    public async Task<(HttpClient Client, TestUser User)> CreateAuthenticatedClientAsync(string role)
    {
        var user = await CreateUserAsync(role);
        return (await CreateClientForAsync(user), user);
    }

    public async Task DisposeAsync()
    {
        if (Factory is not null) // null when InitializeAsync failed: don't hide the real error behind a cleanup crash
        {
            await Factory.DisposeAsync();
        }

        await Database.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "Api";
}
