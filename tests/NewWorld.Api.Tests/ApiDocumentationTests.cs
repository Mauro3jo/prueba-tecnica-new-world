using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
namespace NewWorld.Api.Tests;
[Collection("Postgres")]
public sealed class ApiDocumentationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Contract_is_offline_no_store_and_limited_to_supervisor_in_demo()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString); await using var factory = database.Factory();
        using var anonymous = WorkflowDatabase.Client(factory); Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/openapi.json")).StatusCode);
        using var inspector = WorkflowDatabase.Client(factory); await database.LoginAsync(inspector); Assert.Equal(HttpStatusCode.Forbidden, (await inspector.GetAsync("/api/openapi.json")).StatusCode);
        using var supervisor = WorkflowDatabase.Client(factory); await database.LoginAsync(supervisor, true);
        using var response = await supervisor.GetAsync("/api/openapi.json"); Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.True(response.Headers.CacheControl?.NoStore);
        using var spec = JsonDocument.Parse(await response.Content.ReadAsStringAsync()); Assert.Equal("3.0.3", spec.RootElement.GetProperty("openapi").GetString());
        var paths = spec.RootElement.GetProperty("paths");
        Assert.Equal("Supervisor", paths.GetProperty("/api/inspections/{id}/decision").GetProperty("post").GetProperty("x-required-role").GetString());
        Assert.Contains(paths.GetProperty("/api/inspections").GetProperty("post").GetProperty("parameters").EnumerateArray(), x => x.GetProperty("name").GetString() == "Idempotency-Key");
        Assert.Equal("X-CSRF-TOKEN", paths.GetProperty("/api/vin/decode").GetProperty("post").GetProperty("parameters")[0].GetProperty("name").GetString());
    }
    [Fact]
    public async Task Contract_is_not_mapped_in_production()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var demo = database.Factory();
        await using var production = demo.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string,string?>
            {
                ["Database:ApplyMigrations"] = "false", ["Demo:SeedUsers"] = "false", ["Demo:SeedInspections"] = "false"
            }));
        });
        using var client = WorkflowDatabase.Client(production);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/openapi.json")).StatusCode);
    }
}
