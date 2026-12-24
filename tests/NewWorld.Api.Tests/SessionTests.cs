using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NewWorld.Api.Data;
using NewWorld.Api.Security;

namespace NewWorld.Api.Tests;
[Collection("Postgres")]
public sealed class SessionTests(PostgresFixture postgres)
{
    private WebApplicationFactory<Program> Factory(string environment = "Demo", bool seed = true) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = postgres.ConnectionString,
                ["Demo:SeedUsers"] = seed.ToString(), ["Demo:CredentialsFile"] = postgres.CredentialsFile, ["Database:ApplyMigrations"] = "false"
            }));
        });
    private static HttpClient Client(WebApplicationFactory<Program> factory) => factory.CreateClient(
        new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });
    private static async Task Token(HttpClient client)
    {
        var token = await client.GetFromJsonAsync<JsonElement>("/api/session/csrf");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token.GetProperty("requestToken").GetString());
    }
    private async Task LoginAs(HttpClient client, bool supervisor = false)
    {
        await Token(client);
        var credential = postgres.Credential(supervisor);
        using var response = await client.PostAsJsonAsync("/api/session/login", new
        {
            email = credential.Email, password = credential.Password,
            roles = new[] { "Supervisor" } // Ignored: privilege comes only from the server.
        });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), x => x.StartsWith("newworld.session="));
        Assert.Contains("httponly", cookie.ToLowerInvariant());
        Assert.Contains("samesite=strict", cookie.ToLowerInvariant());
        await Token(client);
    }
    [Fact]
    public async Task Anonymous_requests_are_401_Problem_Details_without_redirect()
    {
        await using var factory = Factory(); using var client = Client(factory);
        using var response = await client.GetAsync("/api/session/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }
    [Fact]
    public async Task Inspector_cannot_inject_supervisor_role_and_probe_has_no_domain_writes()
    {
        await using var factory = Factory(); using var client = Client(factory);
        await LoginAs(client);
        var me = await client.GetFromJsonAsync<JsonElement>("/api/session/me");
        Assert.Equal("Inspector", Assert.Single(me.GetProperty("roles").EnumerateArray()).GetString());
        await using var before = postgres.NewContext();
        var inspections = await before.Inspections.CountAsync(); var events = await before.InspectionEvents.CountAsync();
        using var response = await client.GetAsync("/api/session/supervisor-check");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        await using var fresh = postgres.NewContext();
        Assert.Equal(inspections, await fresh.Inspections.CountAsync());
        Assert.Equal(events, await fresh.InspectionEvents.CountAsync());
    }
    [Fact]
    public async Task Supervisor_passes_role_policy_and_logout_requires_new_CSRF_token()
    {
        await using var factory = Factory(); using var client = Client(factory);
        await Token(client);
        var anonymousToken = client.DefaultRequestHeaders.GetValues("X-CSRF-TOKEN").Single();
        await LoginAs(client, true);
        using var allowed = await client.GetAsync("/api/session/supervisor-check");
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", anonymousToken);
        using var denied = await client.PostAsync("/api/session/logout", null);
        Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);
        await Token(client);
        using var logout = await client.PostAsync("/api/session/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using var ended = await client.GetAsync("/api/session/me");
        Assert.Equal(HttpStatusCode.Unauthorized, ended.StatusCode);
    }
    [Fact]
    public async Task Missing_CSRF_and_invalid_fields_do_not_leak_passwords()
    {
        await using var factory = Factory(); using var client = Client(factory);
        using var missing = await client.PostAsJsonAsync("/api/session/login", new { email = DemoAccounts.InspectorEmail, password = postgres.Credential().Password });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        await Token(client);
        using var bad = await client.PostAsJsonAsync("/api/session/login", new { email = "bad", password = "" });
        var text = await bad.Content.ReadAsStringAsync(); var errors = JsonDocument.Parse(text).RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("email", out _)); Assert.True(errors.TryGetProperty("password", out _));
        Assert.False(text.Contains(postgres.Credential().Password, StringComparison.Ordinal));
    }
    [Theory]
    [InlineData("{", "application/json", 400)]
    [InlineData("null", "application/json", 400)]
    [InlineData("text", "text/plain", 415)]
    public async Task Binding_errors_have_body_field(string body, string contentType, int expected)
    {
        await using var factory = Factory(); using var client = Client(factory);
        using var response = await client.PostAsync("/api/session/login", new StringContent(body, Encoding.UTF8, contentType));
        Assert.Equal((HttpStatusCode)expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("body", out _));
    }
    [Fact]
    public async Task Unknown_and_wrong_credentials_are_generic_and_lockout_is_temporary()
    {
        await using var factory = Factory(); using var client = Client(factory);
        await Token(client);
        try
        {
            foreach (var email in new[] { "unknown@demo.invalid", DemoAccounts.InspectorEmail })
            {
                using var response = await client.PostAsJsonAsync("/api/session/login", new { email, password = Guid.NewGuid().ToString("N") });
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
                Assert.Equal("Credenciales no válidas.", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
            }
            for (var i = 0; i < 4; i++)
                using (var response = await client.PostAsJsonAsync("/api/session/login", new { email = DemoAccounts.InspectorEmail, password = Guid.NewGuid().ToString("N") }))
                    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            await using var scope = factory.Services.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = (await users.FindByEmailAsync(DemoAccounts.InspectorEmail))!;
            Assert.True(await users.IsLockedOutAsync(user));
            Assert.InRange(user.LockoutEnd!.Value - DateTimeOffset.UtcNow, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(16));
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = (await users.FindByEmailAsync(DemoAccounts.InspectorEmail))!;
            Assert.True((await users.SetLockoutEndDateAsync(user, null)).Succeeded);
            Assert.True((await users.ResetAccessFailedCountAsync(user)).Succeeded);
        }
    }
    [Fact]
    public async Task Demo_seed_is_idempotent_and_does_not_reset_hashes()
    {
        await using var factory = Factory(); using var client = Client(factory);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(db.Database.HasPendingModelChanges());
        var original = await db.Users.AsNoTracking().SingleAsync(x => x.Email == DemoAccounts.InspectorEmail);
        await DemoAccounts.SeedAsync(scope.ServiceProvider);
        await DemoAccounts.SeedAsync(scope.ServiceProvider);
        var current = await db.Users.AsNoTracking().SingleAsync(x => x.Email == DemoAccounts.InspectorEmail);
        Assert.Equal(original.PasswordHash, current.PasswordHash);
        Assert.NotNull(current.PasswordHash);
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        Assert.True(await users.CheckPasswordAsync(current, postgres.Credential().Password));
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(postgres.CredentialsFile));
        Assert.Equal(2, await db.Users.CountAsync(x => x.Email == DemoAccounts.InspectorEmail || x.Email == DemoAccounts.SupervisorEmail));
    }
    [Fact]
    public async Task Missing_credential_file_never_rotates_existing_account_passwords()
    {
        await using var factory = Factory(); using var client = Client(factory);
        await using var scope = factory.Services.CreateAsyncScope();
        await using var before = postgres.NewContext();
        var hash = await before.Users.Where(x => x.Email == DemoAccounts.InspectorEmail).Select(x => x.PasswordHash).SingleAsync();
        var backup = postgres.CredentialsFile + ".backup";
        File.Move(postgres.CredentialsFile, backup);
        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => DemoAccounts.SeedAsync(scope.ServiceProvider));
            Assert.False(File.Exists(postgres.CredentialsFile));
            await using var fresh = postgres.NewContext();
            Assert.Equal(hash, await fresh.Users.Where(x => x.Email == DemoAccounts.InspectorEmail).Select(x => x.PasswordHash).SingleAsync());
        }
        finally { File.Move(backup, postgres.CredentialsFile); }
    }

    [Fact]
    public async Task Production_refuses_reserved_demo_login_even_when_database_is_reused()
    {
        await using var demo = Factory(); using var first = Client(demo); await Token(first);
        await using var production = Factory("Production", false); using var client = Client(production);
        using var csrf = await client.GetAsync("/api/session/csrf");
        Assert.Contains("secure", string.Join(";", csrf.Headers.GetValues("Set-Cookie")).ToLowerInvariant());
        await Token(client);
        using var response = await client.PostAsJsonAsync("/api/session/login", new { email = DemoAccounts.InspectorEmail, password = postgres.Credential().Password });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
    [Theory]
    [InlineData("Demo:SeedUsers")]
    [InlineData("Demo:SeedInspections")]
    [InlineData("Database:ApplyMigrations")]
    public async Task Production_refuses_demo_startup_flags(string flag)
    {
        await using var original = Factory("Production", false);
        await using var factory = original.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { [flag] = "true" })));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Task.Run(() => factory.CreateClient()));
        Assert.Contains("Demo environment", error.Message);
    }
}
