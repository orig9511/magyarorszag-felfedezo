using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Momap.ContractTests;

public sealed class OpenApiContractTests(WebApplicationFactory<global::Program> factory) : IClassFixture<WebApplicationFactory<global::Program>>
{
    [Fact]
    public async Task Development_openapi_document_contains_health_routes()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/swagger/v1/swagger.json");
        var document = await response.Content.ReadAsStringAsync();

        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Swagger returned {(int)response.StatusCode}: {document}");
        Assert.Contains("\"openapi\"", document);
        Assert.Contains("\"/health/live\"", document);
        Assert.Contains("\"/health/ready\"", document);
        Assert.Contains("\"/api/v1/counties\"", document);
        Assert.Contains("\"/api/v1/pois/viewport\"", document);
        Assert.Contains("\"/api/v1/events/viewport\"", document);
        Assert.Contains("\"/api/counties\"", document);
        Assert.Contains("\"CountyDto\"", document);
        Assert.Contains("\"PoiPageDto\"", document);
    }
}
