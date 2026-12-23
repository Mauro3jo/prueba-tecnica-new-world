using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NewWorld.Api.Data;
using NewWorld.Api.Inspections;
using NewWorld.Api.Security;
using Npgsql;
namespace NewWorld.Api.Tests;
internal sealed class WorkflowDatabase : IAsyncDisposable
{
    private readonly string admin;
    private readonly string name = "nw_flow_" + Guid.NewGuid().ToString("N");
    private readonly string directory = Path.Combine(Path.GetTempPath(), "nw-flow-credentials-" + Guid.NewGuid().ToString("N"));
    public string ConnectionString { get; private set; } = "";
    public string CredentialsFile => Path.Combine(directory, "accounts.json");
    private WorkflowDatabase(string connection) { admin = new NpgsqlConnectionStringBuilder(connection) { Database = "postgres" }.ConnectionString; }
    public static async Task<WorkflowDatabase> CreateAsync(string connection)
    {
        var value = new WorkflowDatabase(connection);
        await using var admin = new NpgsqlConnection(value.admin); await admin.OpenAsync();
        await using var create = new NpgsqlCommand($"CREATE DATABASE \"{value.name}\"", admin); await create.ExecuteNonQueryAsync();
        value.ConnectionString = new NpgsqlConnectionStringBuilder(value.admin) { Database = value.name }.ConnectionString;
        return value;
    }
    public AppDbContext NewContext() => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).Options);
    public WebApplicationFactory<Program> Factory(IInterceptor? interceptor = null, bool seedInspections = false) => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Demo");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = ConnectionString, ["Database:ApplyMigrations"] = "true",
            ["Demo:SeedUsers"] = "true", ["Demo:SeedInspections"] = seedInspections.ToString(), ["Demo:CredentialsFile"] = CredentialsFile
        }));
        if (interceptor is not null) builder.ConfigureServices(services => services.AddDbContext<AppDbContext>(options => options.AddInterceptors(interceptor)));
    });
    public static HttpClient Client(WebApplicationFactory<Program> factory) => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    public static async Task TokenAsync(HttpClient client)
    {
        var token = await client.GetFromJsonAsync<JsonElement>("/api/session/csrf");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN"); client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token.GetProperty("requestToken").GetString());
    }
    public async Task LoginAsync(HttpClient client, bool supervisor = false, string? email = null, string? password = null)
    {
        await TokenAsync(client);
        var account = JsonSerializer.Deserialize<DemoCredential[]>(await File.ReadAllTextAsync(CredentialsFile))!
            .Single(x => x.Role == (supervisor ? SecuritySetup.Supervisor : SecuritySetup.Inspector));
        using var response = await client.PostAsJsonAsync("/api/session/login", new { email = email ?? account.Email, password = password ?? account.Password });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode); await TokenAsync(client);
    }
    public static object ValidCreate() => new
    {
        vin = "1HGZZZAA8TZ000001", profile = "us-light-1980-2039", documentManufacturer = "Fabricante documental sintético",
        documentCountry = "Procedencia documental ficticia", documentYear = 2020,
        observations = "Ejercicio sintético: se coteja documentación ficticia.", differences = "Año documental 2020 frente a año VIN condicional 2026; requiere revisión."
    };
    public static async Task<InspectionMutation> CreateInspectionAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/inspections", ValidCreate());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<InspectionMutation>())!;
        Assert.Equal($"/api/inspections/{created.Id}", response.Headers.Location?.ToString()); return created;
    }
    public async ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        await using var connection = new NpgsqlConnection(admin); await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"DROP DATABASE \"{name}\" WITH (FORCE)", connection); await command.ExecuteNonQueryAsync();
        if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
    }
}
