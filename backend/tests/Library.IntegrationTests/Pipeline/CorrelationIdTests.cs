using Library.IntegrationTests.Infrastructure;

namespace Library.IntegrationTests.Pipeline;

[Collection(ApiCollection.Name)]
public class CorrelationIdTests(ApiFixture fixture)
{
    private const string Header = "X-Correlation-Id";

    [Fact]
    public async Task Client_supplied_correlation_id_is_echoed()
    {
        using var client = fixture.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        request.Headers.Add(Header, "order-123_abc");

        var response = await client.SendAsync(request);

        response.Headers.GetValues(Header).Single().ShouldBe("order-123_abc");
    }

    [Fact]
    public async Task Missing_or_unsafe_correlation_id_is_replaced_by_a_generated_one()
    {
        using var client = fixture.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        request.Headers.TryAddWithoutValidation(Header, "bad value with spaces <script>");

        var response = await client.SendAsync(request);

        var id = response.Headers.GetValues(Header).Single();
        id.ShouldNotContain("script");
        id.Length.ShouldBe(32);
    }
}
