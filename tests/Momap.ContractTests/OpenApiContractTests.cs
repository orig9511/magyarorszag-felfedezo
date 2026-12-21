using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Momap.ContractTests;

public sealed class OpenApiContractTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Development_openapi_document_contains_health_routes()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/swagger/v1/swagger.json");
        var document = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"openapi\"", document);
        Assert.Contains("\"/health/live\"", document);
        Assert.Contains("\"/health/ready\"", document);
    }
}
