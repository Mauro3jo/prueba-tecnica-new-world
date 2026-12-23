using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
namespace NewWorld.Api.Tests;
[Collection("Postgres")]
public sealed class VinEndpointTests(PostgresFixture postgres)
{
    private WebApplicationFactory<Program> Factory() => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Demo");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = postgres.ConnectionString,
            ["Demo:SeedUsers"] = "true", ["Demo:CredentialsFile"] = postgres.CredentialsFile, ["Database:ApplyMigrations"] = "false"
        }));
    });
    private static async Task Token(HttpClient client)
    {
        var token = await client.GetFromJsonAsync<JsonElement>("/api/session/csrf");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token.GetProperty("requestToken").GetString());
    }
    private async Task Login(HttpClient client, bool supervisor = false)
    {
        await Token(client);
        var account = postgres.Credential(supervisor);
        using var response = await client.PostAsJsonAsync("/api/session/login", new { account.Email, account.Password });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await Token(client);
    }
    [Fact]
    public async Task Anonymous_query_is_401_no_redirect_and_not_cached()
    {
        await using var factory = Factory(); using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/vin/decode", new { vin = "1HGZZZAA8TZ000001" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location); Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Both_roles_decode_with_CSRF_without_persisting_inspection_or_history(bool supervisor)
    {
        await using var factory = Factory(); using var client = factory.CreateClient();
        await Login(client, supervisor);
        await using var before = postgres.NewContext();
        var count = await before.Inspections.CountAsync(); var events = await before.InspectionEvents.CountAsync();
        using var response = await client.PostAsJsonAsync("/api/vin/decode", new { vin = "1HGZZZAA8TZ000001", profile = "us-light-1980-2039" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2026, body.GetProperty("modelYear").GetProperty("year").GetInt32());
        Assert.Equal("Matches", body.GetProperty("checkDigit").GetProperty("status").GetString());
        Assert.Contains("no certifica", body.GetProperty("authenticityNotice").GetString());
        await using var fresh = postgres.NewContext();
        Assert.Equal(count, await fresh.Inspections.CountAsync()); Assert.Equal(events, await fresh.InspectionEvents.CountAsync());
    }
    [Fact]
    public async Task Authenticated_query_requires_CSRF_and_preserves_field_errors()
    {
        await using var factory = Factory(); using var client = factory.CreateClient(); await Login(client);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        using var denied = await client.PostAsJsonAsync("/api/vin/decode", new { vin = "1HGZZZAA8TZ000001" });
        Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);
        await Token(client);
        using var invalid = await client.PostAsJsonAsync("/api/vin/decode", new { vin = "bad", profile = "unknown" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var problem = await invalid.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("vin", out _));
        Assert.True(problem.GetProperty("errors").TryGetProperty("profile", out _));
    }
    [Fact]
    public async Task Missing_vin_and_non_requirement_basis_return_named_fields()
    {
        await using var factory = Factory(); using var client = factory.CreateClient(); await Login(client);
        using var response = await client.PostAsJsonAsync("/api/vin/decode", new { profile = "declared-not-required", nonApplicabilityBasis = " " });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("vin", out _));
        Assert.True(problem.GetProperty("errors").TryGetProperty("nonApplicabilityBasis", out _));
    }

    [Fact]
    public async Task Digit_mismatch_and_unknown_manufacturer_are_reports_not_adulteration_verdicts()
    {
        await using var factory = Factory(); using var client = factory.CreateClient(); await Login(client);
        using var response = await client.PostAsJsonAsync("/api/vin/decode", new { vin = "ZZZAAAAA0AA000001", profile = "us" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Unknown", body.GetProperty("manufacturer").GetProperty("status").GetString());
        Assert.Equal("Mismatch", body.GetProperty("checkDigit").GetProperty("status").GetString());
        Assert.True(body.GetProperty("structureValid").GetBoolean());
    }
    [Theory]
    [InlineData("{", "application/json", 400)]
    [InlineData("null", "application/json", 400)]
    [InlineData("{\"vin\":7}", "application/json", 400)]
    [InlineData("text", "text/plain", 415)]
    public async Task Binding_errors_match_existing_Problem_Details_contract(string body, string type, int status)
    {
        await using var factory = Factory(); using var client = factory.CreateClient(); await Login(client);
        using var response = await client.PostAsync("/api/vin/decode", new StringContent(body, Encoding.UTF8, type));
        Assert.Equal((HttpStatusCode)status, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("body", out _));
    }
}
