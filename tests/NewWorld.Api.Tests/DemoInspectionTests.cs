using System.Net;
using System.Net.Http.Json;
using System.Data.Common;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using NewWorld.Api.Inspections;
using NewWorld.Api.Models;
using NewWorld.Api.Security;
using NewWorld.Api.Vin;
namespace NewWorld.Api.Tests;
[Collection("Postgres")]
public sealed class DemoInspectionTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Clean_demo_has_six_synthetic_records_valid_snapshots_correct_roles_versions_and_eight_events()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(seedInspections: true); using var inspector = WorkflowDatabase.Client(factory); using var supervisor = WorkflowDatabase.Client(factory);
        await database.LoginAsync(inspector); await database.LoginAsync(supervisor, true);
        var inspectorId = (await inspector.GetFromJsonAsync<JsonElement>("/api/session/me")).GetProperty("id").GetGuid();
        var supervisorId = (await supervisor.GetFromJsonAsync<JsonElement>("/api/session/me")).GetProperty("id").GetGuid();
        var page = (await inspector.GetFromJsonAsync<InspectionPage>("/api/inspections?pageSize=50"))!;
        Assert.Equal(6, page.Total); Assert.Equal(4, page.Items.Count(x => x.State == "Pending")); Assert.Single(page.Items, x => x.State == "Approved"); Assert.Single(page.Items, x => x.State == "Rejected");
        await using var db = database.NewContext(); var rows = await db.Inspections.AsNoTracking().ToArrayAsync(); var events = await db.InspectionEvents.AsNoTracking().ToArrayAsync();
        Assert.Equal(8, events.Length); Assert.Equal(DemoInspections.BatchId, (await db.DemoSeedRuns.SingleAsync()).Id);
        foreach (var row in rows)
        {
            Assert.Contains("DEMO", row.Observations); Assert.Equal(inspectorId, row.CreatedById);
            var report = JsonSerializer.Deserialize<VinReport>(row.VinReportJson!, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            Assert.Equal(row.Vin, report.Vin); Assert.Equal(report.Manufacturer.Name ?? "", row.DocumentManufacturer); Assert.Equal("", row.DocumentCountry); Assert.Contains("no certifica", report.AuthenticityNotice);
            var history = events.Where(x => x.InspectionId == row.Id).ToArray(); var creation = Assert.Single(history, x => x.Kind == EventKind.Created);
            Assert.Equal(inspectorId, creation.ActorId); Assert.Equal(row.CreatedAt, creation.OccurredAt);
            if (row.State == InspectionState.Pending) { Assert.Equal(1, row.Version); Assert.Single(history); }
            else
            {
                Assert.Equal(2, row.Version); Assert.Equal(2, history.Length); var decision = Assert.Single(history, x => x.Kind != EventKind.Created);
                Assert.Equal(supervisorId, decision.ActorId); Assert.True(decision.OccurredAt > creation.OccurredAt);
                Assert.Equal(row.State == InspectionState.Approved ? EventKind.Approved : EventKind.Rejected, decision.Kind);
                Assert.Equal("Matches", report.CheckDigit.Status);
            }
        }
        var detail = (await inspector.GetFromJsonAsync<InspectionDetail>("/api/inspections/" + rows.Single(x => x.Vin == "1HGZZZAA8TZ000001").Id))!;
        Assert.Contains(detail.Report!.Findings, x => x.Code == "DOCUMENT_YEAR_DIFFERENCE"); Assert.Equal(2020, detail.DocumentYear); Assert.Equal(2026, detail.Report.ModelYear.Year);
        var reports = rows.Select(x => JsonSerializer.Deserialize<VinReport>(x.VinReportJson!, new JsonSerializerOptions(JsonSerializerDefaults.Web))!).ToArray();
        Assert.Contains(reports, x => x.CheckDigit.Status == "Mismatch"); Assert.Contains(reports, x => x.Manufacturer.Name is null && x.ModelYear.Year is null);
        Assert.Contains(reports, x => x.ModelYear.Candidates.Length == 2);
        using var forbidden = await inspector.PostAsJsonAsync("/api/inspections/" + detail.Id + "/decision", new { version = 1, decision = "approve", reason = "Intento sintético sin rol." });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }
    [Fact]
    public async Task Repeated_startup_preserves_user_inspection_changed_demo_decision_all_events_and_generated_accounts()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        string before; byte[] credentialDigest;
        await using (var first = database.Factory(seedInspections: true))
        {
            using var inspector = WorkflowDatabase.Client(first); using var supervisor = WorkflowDatabase.Client(first);
            await database.LoginAsync(inspector); await database.LoginAsync(supervisor, true);
            var created = await WorkflowDatabase.CreateInspectionAsync(inspector);
            using var resolved = await supervisor.PostAsJsonAsync($"/api/inspections/{created.Id}/decision", new { version = 1, decision = "reject", reason = "Decisión de usuario sintético que debe conservarse." });
            Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
            await using var context = database.NewContext(); var demo = await context.Inspections.SingleAsync(x => x.Vin == "1HGZZZAA8TZ000001" && x.Id != created.Id);
            using var changedDemo = await supervisor.PostAsJsonAsync($"/api/inspections/{demo.Id}/decision", new { version = 1, decision = "approve", reason = "Revisión de ejemplo modificada por el usuario de prueba." });
            Assert.Equal(HttpStatusCode.OK, changedDemo.StatusCode);
            before = await Snapshot(database);
            credentialDigest = System.Security.Cryptography.SHA256.HashData(await File.ReadAllBytesAsync(database.CredentialsFile));
        }
        for (var restart = 0; restart < 2; restart++)
        {
            await using var repeated = database.Factory(seedInspections: true); using var client = WorkflowDatabase.Client(repeated); await database.LoginAsync(client);
            Assert.True(before == await Snapshot(database), "Restart altered inspection, history, seed marker or user identity/hash.");
            var currentDigest = System.Security.Cryptography.SHA256.HashData(await File.ReadAllBytesAsync(database.CredentialsFile));
            Assert.True(credentialDigest.SequenceEqual(currentDigest));
            var page = (await client.GetFromJsonAsync<InspectionPage>("/api/inspections?pageSize=50"))!; Assert.Equal(7, page.Total);
            await using var fresh = database.NewContext(); Assert.Equal(11, await fresh.InspectionEvents.CountAsync()); Assert.Single(await fresh.DemoSeedRuns.ToArrayAsync());
        }
    }
    [Fact]
    public async Task Failed_seed_history_after_first_SQL_write_rolls_back_batch_and_marker_then_retry_succeeds()
    {
        var failure = new FailSeedHistory();
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using (var broken = database.Factory(failure, seedInspections: true))
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Task.Run(() => broken.CreateClient()));
            Assert.Contains("Forced seed history failure", error.Message); Assert.True(failure.SixRowsVisibleInsideTransaction);
        }
        await using (var fresh = database.NewContext())
        {
            Assert.Equal(0, await fresh.Inspections.CountAsync()); Assert.Equal(0, await fresh.InspectionEvents.CountAsync()); Assert.Equal(0, await fresh.DemoSeedRuns.CountAsync()); Assert.Equal(2, await fresh.Users.CountAsync());
        }
        await using var retried = database.Factory(seedInspections: true); using var client = WorkflowDatabase.Client(retried); await database.LoginAsync(client);
        await using var complete = database.NewContext(); Assert.Equal(6, await complete.Inspections.CountAsync()); Assert.Equal(8, await complete.InspectionEvents.CountAsync()); Assert.Single(await complete.DemoSeedRuns.ToArrayAsync());
    }
    [Fact]
    public async Task Inspection_seed_requires_explicit_user_seed_configuration()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var original = database.Factory();
        await using var invalid = original.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?> { ["Demo:SeedUsers"] = "false", ["Demo:SeedInspections"] = "true" })));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Task.Run(() => invalid.CreateClient())); Assert.Contains("Demo:SeedUsers", error.Message);
    }
    private static async Task<string> Snapshot(WorkflowDatabase database)
    {
        await using var fresh = database.NewContext();
        return JsonSerializer.Serialize(new { Rows = await fresh.Inspections.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), Events = await fresh.InspectionEvents.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), Batches = await fresh.DemoSeedRuns.AsNoTracking().ToArrayAsync(), Users = await fresh.Users.AsNoTracking().OrderBy(x => x.Id).Select(x => new { x.Id, x.Email, x.PasswordHash }).ToArrayAsync() });
    }
}
internal sealed class FailSeedHistory : SaveChangesInterceptor
{
    public bool SixRowsVisibleInsideTransaction { get; private set; }
    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data, int result, CancellationToken token = default)
    {
        if (data.Context!.ChangeTracker.Entries<Inspection>().Count() == 6 && data.Context.Database.CurrentTransaction is not null)
        {
            await using var command = data.Context.Database.GetDbConnection().CreateCommand(); command.Transaction = data.Context.Database.CurrentTransaction.GetDbTransaction();
            command.CommandText = "SELECT COUNT(*) FROM \"Inspections\""; SixRowsVisibleInsideTransaction = Convert.ToInt64(await command.ExecuteScalarAsync(token)) == 6;
        }
        return result;
    }
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken token = default)
    {
        if (data.Context!.ChangeTracker.Entries<InspectionEvent>().Any(x => x.State == EntityState.Added)) throw new InvalidOperationException("Forced seed history failure.");
        return ValueTask.FromResult(result);
    }
}
