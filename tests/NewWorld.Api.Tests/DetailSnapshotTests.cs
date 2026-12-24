using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NewWorld.Api.Inspections;
namespace NewWorld.Api.Tests;
[Collection("Postgres")]
public sealed class DetailSnapshotTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Decision_between_record_and_events_reads_does_not_mix_snapshots()
    {
        var barrier = new DetailReadBarrier();
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(barrier); using var inspector = WorkflowDatabase.Client(factory); using var supervisor = WorkflowDatabase.Client(factory);
        await database.LoginAsync(inspector); await database.LoginAsync(supervisor, true); var created = await WorkflowDatabase.CreateInspectionAsync(inspector);
        barrier.Enabled = true;
        var pendingRead = inspector.GetFromJsonAsync<InspectionDetail>($"/api/inspections/{created.Id}");
        await barrier.BeforeEvents.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            using var decision = await supervisor.PostAsJsonAsync($"/api/inspections/{created.Id}/decision", new { version = 1, decision = "approve", reason = "Intercalación sintética de lectura." });
            Assert.Equal(HttpStatusCode.OK, decision.StatusCode);
        }
        finally { barrier.Release.TrySetResult(); }
        var original = (await pendingRead.WaitAsync(TimeSpan.FromSeconds(10)))!;
        Assert.Equal("Pending", original.State); Assert.Equal(1, original.Version); Assert.Equal("Created", Assert.Single(original.Events).Kind);
        var current = (await inspector.GetFromJsonAsync<InspectionDetail>($"/api/inspections/{created.Id}"))!;
        Assert.Equal("Approved", current.State); Assert.Equal(2, current.Version); Assert.Equal(2, current.Events.Length);
    }
}
internal sealed class DetailReadBarrier : DbCommandInterceptor
{
    public bool Enabled { get; set; }
    public TaskCompletionSource BeforeEvents { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData data, InterceptionResult<DbDataReader> result, CancellationToken token = default)
    {
        if (Enabled && command.CommandText.Contains("InspectionDetail.Events", StringComparison.Ordinal))
        { Enabled = false; BeforeEvents.TrySetResult(); await Release.Task.WaitAsync(TimeSpan.FromSeconds(10), token); }
        return result;
    }
}
