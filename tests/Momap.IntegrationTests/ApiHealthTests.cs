using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Momap.Api.Middleware;

namespace Momap.IntegrationTests;

public sealed class ApiHealthTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_endpoints_return_success(string path)
    {
        using var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Valid_correlation_id_is_returned_and_unknown_route_uses_problem_details()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/not-a-route");
        request.Headers.Add("X-Correlation-ID", "phase01-contract-1");

        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("phase01-contract-1", response.Headers.GetValues("X-Correlation-ID").Single());
        Assert.Contains("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("traceId", body);
    }

    [Fact]
    public async Task Correlation_id_is_returned_when_exception_handler_writes_http_500()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddProblemDetails();

        await using var app = builder.Build();
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseExceptionHandler();
        app.Run(static _ => throw new InvalidOperationException("Regression test exception."));
        await app.StartAsync();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/throws");
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, "phase01-error-1");

        using var response = await app.GetTestClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("phase01-error-1", response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single());
        Assert.Contains("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
