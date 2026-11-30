using System.Net;
using Library.IntegrationTests.Infrastructure;

namespace Library.IntegrationTests.Pipeline;

[Collection(ApiCollection.Name)]
public class SwaggerTests(ApiFixture fixture)
{
    [Fact]
    public async Task OpenApi_document_is_published_when_enabled()
    {
        using var client = fixture.CreateClient();

        var response = await client.GetAsync("/swagger/v1/swagger.json");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain("Library Management System API");
    }
}
