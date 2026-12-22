using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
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

    [Fact]
    public async Task Stalled_database_handshake_has_one_deadline_and_does_not_block_API_or_liveness()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        await using var factory = new TestApi($"Host=127.0.0.1;Port={port};Database=stall;Username=test;Timeout=60;Command Timeout=60");
        using var client = factory.CreateClient();
        await client.GetAsync("/health/live"); // Start the host before measuring the probe.
        var accepted = listener.AcceptTcpClientAsync();
        var timer = Stopwatch.StartNew();
        var ready = client.GetAsync("/health/ready");
        using var socket = await accepted.WaitAsync(TimeSpan.FromSeconds(3));
        // Real TCP peer accepts but never answers PostgreSQL/SSL negotiation.
        var status = client.GetAsync("/api/status");
        var live = client.GetAsync("/health/live");
        var independent = await Task.WhenAll(status, live).WaitAsync(TimeSpan.FromMilliseconds(750));
        foreach (var item in independent)
        {
            Assert.Equal(HttpStatusCode.OK, item.StatusCode);
            item.Dispose();
        }
        using var response = await ready.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync());
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(2), $"Readiness took {timer.Elapsed.TotalMilliseconds:0} ms");
    }

    public sealed record Status(string name, string status);
    private sealed class TestApi(string connection = "") : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["ConnectionStrings:Postgres"] = connection }));
    }
}
