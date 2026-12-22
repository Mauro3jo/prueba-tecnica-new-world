using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace NewWorld.Api.Tests;

public sealed class HealthTests
{
    [Fact]
    public async Task Status_returns_expected_contract_through_http()
    {
        await using var factory = new TestApi();
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/api/status");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var status = await response.Content.ReadFromJsonAsync<Status>();
        Assert.Equal("ok", status!.status);
        Assert.Equal("New World API", status.name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Host=127.0.0.1;Port=1;Database=unreachable;Username=test;Pooling=false")]
    public async Task Liveness_survives_missing_or_unreachable_database(string connection)
    {
        await using var factory = new TestApi(connection);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("Host=127.0.0.1;Port=1;Database=unreachable;Username=test;Pooling=false")]
    [InlineData("not a connection string")]
    public async Task Readiness_returns_503_without_leaking_configuration(string connection)
    {
        await using var factory = new TestApi(connection);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync());
    }

    public sealed record Status(string name, string status);
    private sealed class TestApi(string connection = "") : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["ConnectionStrings:Postgres"] = connection }));
    }
}
