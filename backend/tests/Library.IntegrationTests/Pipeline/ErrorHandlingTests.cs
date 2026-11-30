using System.Net;
using System.Text.Json;
using Library.IntegrationTests.Infrastructure;

namespace Library.IntegrationTests.Pipeline;

[Collection(ApiCollection.Name)]
public class ErrorHandlingTests(ApiFixture fixture)
{
    [Theory]
    [InlineData("not-found", HttpStatusCode.NotFound)]
    [InlineData("conflict", HttpStatusCode.Conflict)]
    [InlineData("domain", HttpStatusCode.Conflict)]
    [InlineData("validation", HttpStatusCode.BadRequest)]
    [InlineData("crash", HttpStatusCode.InternalServerError)]
    public async Task Exceptions_become_problem_details_with_correct_status(string trigger, HttpStatusCode expected)
    {
        using var client = fixture.CreateClient();

        var response = await client.GetAsync($"/test-only/errors/{trigger}");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        response.StatusCode.ShouldBe(expected);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        body.RootElement.GetProperty("status").GetInt32().ShouldBe((int)expected);
        body.RootElement.TryGetProperty("traceId", out _).ShouldBeTrue();
        body.RootElement.TryGetProperty("correlationId", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Validation_errors_are_listed_per_field()
    {
        using var client = fixture.CreateClient();

        var response = await client.GetAsync("/test-only/errors/validation");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        body.RootElement.GetProperty("errors").GetProperty("Title")[0].GetString().ShouldBe("Title is required.");
    }

    [Fact]
    public async Task Unexpected_errors_never_leak_internal_details()
    {
        using var client = fixture.CreateClient();

        var body = await (await client.GetAsync("/test-only/errors/crash")).Content.ReadAsStringAsync();

        body.ShouldNotContain("super-secret");
        body.ShouldNotContain("InvalidOperationException");
    }

    [Fact]
    public async Task Unknown_route_returns_401_to_anonymous_callers_and_404_problem_details_to_authenticated_ones()
    {
        // Fallback authorization policy also covers unmatched URLs: anonymous callers can't probe which routes exist.
        using var anonymous = fixture.CreateClient();
        (await anonymous.GetAsync("/api/v1/does-not-exist")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var (client, _) = await fixture.CreateAuthenticatedClientAsync(Library.Domain.Identity.RoleNames.Member);
        using (client)
        {
            var response = await client.GetAsync("/api/v1/does-not-exist");
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        }
    }
}
