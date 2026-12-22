using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace NewWorld.Api;

public sealed class DatabaseReadiness(IConfiguration configuration) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var configured = configuration.GetConnectionString("Postgres");
        if (string.IsNullOrWhiteSpace(configured)) return HealthCheckResult.Unhealthy("PostgreSQL no configurado.");
        try
        {
            var settings = new NpgsqlConnectionStringBuilder(configured) { Timeout = 2, CommandTimeout = 2 };
            await using var connection = new NpgsqlConnection(settings.ConnectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand("SELECT 1", connection);
            await command.ExecuteScalarAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception error) when (error is NpgsqlException or TimeoutException or ArgumentException)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL no disponible.");
        }
    }
}
