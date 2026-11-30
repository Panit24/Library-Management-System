using System.Net;
using System.Text.Json;
using Library.IntegrationTests.Infrastructure;

namespace Library.IntegrationTests.Pipeline;

[Collection(ApiCollection.Name)]
public class HealthCheckTests(ApiFixture fixture)
{
    [Fact]
    public async Task Liveness_is_healthy_without_checking_dependencies()
    {
        using var client = fixture.CreateClient();

        var response = await client.GetAsync("/health/live");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Readiness_reports_the_real_database_as_healthy()
    {
        using var client = fixture.CreateClient();

        var response = await client.GetAsync("/health/ready");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.RootElement.GetProperty("status").GetString().ShouldBe("Healthy");
        body.RootElement.GetProperty("checks")[0].GetProperty("name").GetString().ShouldBe("database");
    }

    [Fact]
    public async Task Readiness_fails_with_503_but_liveness_stays_up_when_database_is_unreachable()
    {
        await using var factory = new LibraryApiFactory("Host=127.0.0.1;Port=1;Database=none;Username=none;Timeout=2");
        using var client = factory.CreateClient();

        (await client.GetAsync("/health/ready")).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await client.GetAsync("/health/live")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
