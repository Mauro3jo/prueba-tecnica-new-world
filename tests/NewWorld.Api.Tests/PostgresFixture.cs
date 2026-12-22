using System.Text.Json;
using NewWorld.Api.Security;
using Microsoft.EntityFrameworkCore;
using NewWorld.Api.Data;
using Npgsql;
using Testcontainers.PostgreSql;

namespace NewWorld.Api.Tests;
[CollectionDefinition("Postgres", DisableParallelization = true)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>;
public sealed class PostgresFixture : IAsyncLifetime
{
    private PostgreSqlContainer? container;
    private string admin = "";
    private readonly string name = "nw_tests_" + Guid.NewGuid().ToString("N");
    public string CredentialsFile { get; } = Path.Combine(Path.GetTempPath(), "nw-credentials-" + Guid.NewGuid().ToString("N"), "accounts.json");
    public DemoCredential Credential(bool supervisor = false) => JsonSerializer.Deserialize<DemoCredential[]>(File.ReadAllText(CredentialsFile))!
        .Single(x => x.Role == (supervisor ? SecuritySetup.Supervisor : SecuritySetup.Inspector));
    public string ConnectionString { get; private set; } = "";
    public AppDbContext NewContext() => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).Options);
    public async Task InitializeAsync()
    {
        admin = Environment.GetEnvironmentVariable("NEW_WORLD_TEST_POSTGRES") ?? "";
        if (string.IsNullOrWhiteSpace(admin))
        {
            container = new PostgreSqlBuilder("postgres:17-alpine").WithDatabase("postgres")
                .WithUsername("postgres").WithPassword(Guid.NewGuid().ToString("N")).Build();
            await container.StartAsync();
            admin = container.GetConnectionString();
        }
        await using var connection = new NpgsqlConnection(admin);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection);
        await command.ExecuteNonQueryAsync();
        ConnectionString = new NpgsqlConnectionStringBuilder(admin) { Database = name }.ConnectionString;
        await using var db = NewContext();
        await db.Database.MigrateAsync();
    }
    public async Task DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        if (ConnectionString.Length > 0)
        {
            await using var connection = new NpgsqlConnection(admin);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"DROP DATABASE \"{name}\" WITH (FORCE)", connection);
            await command.ExecuteNonQueryAsync();
        }
        if (container is not null) await container.DisposeAsync();
        if (File.Exists(CredentialsFile)) Directory.Delete(Path.GetDirectoryName(CredentialsFile)!, recursive: true);
    }
}
