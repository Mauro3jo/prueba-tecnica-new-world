using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace NewWorld.Api;

public sealed class DatabaseReadiness(IConfiguration configuration) : IHealthCheck
{
    // One budget for the whole probe, not a fresh timeout for each driver/network phase.
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(1);

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var configured = configuration.GetConnectionString("Postgres");
        if (string.IsNullOrWhiteSpace(configured)) return HealthCheckResult.Unhealthy("PostgreSQL no configurado.");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Budget);
        try
        {
            // Bound the HTTP probe even if a driver's cancellation/cleanup takes longer.
            return await ProbeAsync(configured, deadline.Token).WaitAsync(deadline.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL no disponible dentro del plazo.");
        }
    }

    private static async Task<HealthCheckResult> ProbeAsync(string configured, CancellationToken token)
    {
        try
        {
            // Readiness uses a fresh connection: no stale pool lease or maintenance wait.
            var settings = new NpgsqlConnectionStringBuilder(configured)
                { Timeout = 2, CommandTimeout = 2, Pooling = false };
            await using var connection = new NpgsqlConnection(settings.ConnectionString);
            await connection.OpenAsync(token);
            await using var command = new NpgsqlCommand("SELECT 1", connection);
            await command.ExecuteScalarAsync(token);
            return HealthCheckResult.Healthy();
        }
        catch (Exception error) when (error is NpgsqlException or TimeoutException or ArgumentException or OperationCanceledException)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL no disponible.");
        }
    }
}
