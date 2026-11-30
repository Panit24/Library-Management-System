using System.Net;
using System.Net.Http.Headers;
using Library.Application.Identity;
using Library.Domain.Identity;
using Library.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Library.IntegrationTests.Auth;

[Collection(ApiCollection.Name)]
public class AuthenticationTests(ApiFixture fixture)
{
    private const string Register = "/api/v1/auth/register";
    private const string Login = "/api/v1/auth/login";
    private const string Me = "/api/v1/auth/me";

    private static object NewRegistration(string? email = null) => new
    {
        email = email ?? $"new-{Guid.NewGuid():N}@test.local",
        password = "Secret123",
        firstName = "Nora",
        lastName = "Reader",
    };

    [Fact]
    public async Task Register_creates_a_member_returns_token_and_stores_only_a_bcrypt_hash()
    {
        using var client = fixture.CreateClient();
        var email = $"Mixed.Case-{Guid.NewGuid():N}@Test.Local";

        var response = await client.PostJsonAsync(Register, NewRegistration(email));
        var auth = await response.ReadAsAsync<AuthResponse>();

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        auth.AccessToken.ShouldNotBeNullOrWhiteSpace();
        auth.User.Role.ShouldBe(RoleNames.Member);
        auth.User.Email.ShouldBe(email.ToLowerInvariant());

        await using var db = fixture.Database.CreateDbContext();
        var stored = await db.Users.SingleAsync(u => u.Id == auth.User.Id);
        stored.PasswordHash.ShouldStartWith("$2");
        stored.PasswordHash.ShouldNotContain("Secret123");
    }

    [Fact]
    public async Task Register_ignores_any_attempt_to_choose_a_role()
    {
        using var client = fixture.CreateClient();

        var response = await client.PostJsonAsync(Register, new
        {
            email = $"sneaky-{Guid.NewGuid():N}@test.local", password = "Secret123", firstName = "S", lastName = "N", role = "Admin",
        });

        (await response.ReadAsAsync<AuthResponse>()).User.Role.ShouldBe(RoleNames.Member);
    }

    [Fact]
    public async Task Register_with_existing_email_in_different_case_returns_409()
    {
        using var client = fixture.CreateClient();
        var email = $"dup-{Guid.NewGuid():N}@test.local";
        (await client.PostJsonAsync(Register, NewRegistration(email))).EnsureSuccessStatusCode();

        var response = await client.PostJsonAsync(Register, NewRegistration(email.ToUpperInvariant()));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Register_with_invalid_data_returns_400_with_field_errors()
    {
        using var client = fixture.CreateClient();

        var response = await client.PostJsonAsync(Register, new { email = "not-an-email", password = "short", firstName = "", lastName = "X" });
        using var body = await response.ReadJsonAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = body.RootElement.GetProperty("errors");
        errors.TryGetProperty("Email", out _).ShouldBeTrue();
        errors.TryGetProperty("Password", out _).ShouldBeTrue();
        errors.TryGetProperty("FirstName", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Login_with_valid_credentials_returns_token_that_works_on_protected_endpoint()
    {
        var user = await fixture.CreateUserAsync(RoleNames.Librarian);
        using var client = fixture.CreateClient();

        var auth = await (await client.PostJsonAsync(Login, new { email = user.Email.ToUpperInvariant(), password = user.Password })).ReadAsAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var me = await (await client.GetAsync(Me)).ReadAsAsync<UserDto>();

        auth.ExpiresAt.ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddMinutes(50));
        me.Id.ShouldBe(user.Id);
        me.Role.ShouldBe(RoleNames.Librarian);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_fail_identically_with_401()
    {
        var user = await fixture.CreateUserAsync(RoleNames.Member);
        using var client = fixture.CreateClient();

        var wrongPassword = await client.PostJsonAsync(Login, new { email = user.Email, password = "Wrong123" });
        var unknownEmail = await client.PostJsonAsync(Login, new { email = "nobody@test.local", password = "Wrong123" });

        wrongPassword.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        unknownEmail.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var a = await wrongPassword.ReadJsonAsync();
        using var b = await unknownEmail.ReadJsonAsync();
        a.RootElement.GetProperty("detail").GetString().ShouldBe(b.RootElement.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Deactivated_user_cannot_log_in()
    {
        var user = await fixture.CreateUserAsync(RoleNames.Member, isActive: false);
        using var client = fixture.CreateClient();

        var response = await client.PostJsonAsync(Login, new { email = user.Email, password = user.Password });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-jwt")]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIiwicm9sZSI6IkFkbWluIn0.forged-signature")]
    public async Task Protected_endpoint_rejects_missing_malformed_or_forged_tokens(string? token)
    {
        using var client = fixture.CreateClient();
        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        var response = await client.GetAsync(Me);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
