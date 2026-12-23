using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;
using NewWorld.Api;
using Npgsql;
namespace NewWorld.Api.Tests;
public sealed class ApiErrorsTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Transient_database_failure_is_503_without_inner_exception_details(bool wrapped)
    {
        Exception failure = new NpgsqlException("private connection detail", new TimeoutException("private timeout detail"));
        if (wrapped) failure = new InvalidOperationException("provider execution wrapper", failure);
        var (status, body) = await Handle(failure);
        Assert.Equal(503, status); Assert.Equal(503, body.GetProperty("status").GetInt32());
        Assert.Contains("temporalmente", body.GetProperty("title").GetString());
        Assert.False(body.ToString().Contains("private", StringComparison.Ordinal));
        Assert.Equal("/api/session/login", body.GetProperty("instance").GetString()); Assert.True(body.TryGetProperty("traceId", out _));
    }
    [Fact]
    public async Task Unexpected_failure_stays_generic_500_without_a_false_retry_success_claim()
    {
        var (status, body) = await Handle(new InvalidOperationException("private internals"));
        Assert.Equal(500, status); Assert.False(body.ToString().Contains("private", StringComparison.Ordinal));
    }
    private static async Task<(int, JsonElement)> Handle(Exception error)
    {
        var context = new DefaultHttpContext(); context.RequestServices = new ServiceCollection().AddOptions().BuildServiceProvider(); context.Request.Path = "/api/session/login"; context.Response.Body = new MemoryStream();
        Assert.True(await new ApiErrors().TryHandleAsync(context, error, CancellationToken.None));
        Assert.Contains("application/problem+json", context.Response.ContentType); context.Response.Body.Position = 0;
        return (context.Response.StatusCode, (await JsonDocument.ParseAsync(context.Response.Body)).RootElement.Clone());
    }
}
