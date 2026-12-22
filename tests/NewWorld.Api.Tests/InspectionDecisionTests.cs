using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using NewWorld.Api.Data;
using NewWorld.Api.Inspections;
using NewWorld.Api.Models;
using NewWorld.Api.Security;
namespace NewWorld.Api.Tests;
[Collection("Postgres")]
public sealed class InspectionDecisionTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Inspector_real_decision_action_is_403_without_state_version_or_history_writes()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(); using var inspector = WorkflowDatabase.Client(factory); await database.LoginAsync(inspector);
        var created = await WorkflowDatabase.CreateInspectionAsync(inspector);
        using var response = await inspector.PostAsJsonAsync($"/api/inspections/{created.Id}/decision", new { version = 1, decision = "approve", reason = "Intento sintético no autorizado" });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode); Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        await using var fresh = database.NewContext(); var row = await fresh.Inspections.SingleAsync();
        Assert.Equal(InspectionState.Pending, row.State); Assert.Equal(1, row.Version); Assert.Single(await fresh.InspectionEvents.ToArrayAsync());
    }
    [Fact]
    public async Task Supervisor_resolves_once_and_a_stale_version_or_replay_gets_409()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(); using var inspector = WorkflowDatabase.Client(factory); using var supervisor = WorkflowDatabase.Client(factory);
        await database.LoginAsync(inspector); await database.LoginAsync(supervisor, true);
        var created = await WorkflowDatabase.CreateInspectionAsync(inspector);
        var opened = (await supervisor.GetFromJsonAsync<InspectionDetail>($"/api/inspections/{created.Id}"))!;
        using var first = await supervisor.PostAsJsonAsync($"/api/inspections/{created.Id}/decision", new { version = opened.Version, decision = "reject", reason = "Diferencia documental sintética pendiente de aclaración." });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        foreach (var version in new long[] { opened.Version, 2 })
        {
            using var repeated = await supervisor.PostAsJsonAsync($"/api/inspections/{created.Id}/decision", new { version, decision = "approve", reason = "No debe duplicarse." });
            Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode); Assert.Equal("application/problem+json", repeated.Content.Headers.ContentType?.MediaType);
        }
        await using var fresh = database.NewContext(); var row = await fresh.Inspections.SingleAsync(); var events = await fresh.InspectionEvents.ToArrayAsync();
        Assert.Equal(InspectionState.Rejected, row.State); Assert.Equal(2, row.Version); Assert.Equal(2, events.Length);
        Assert.Single(events, x => x.Kind == EventKind.Rejected);
    }
    [Fact]
    public async Task Failed_decision_event_rolls_back_the_already_written_state_and_version()
    {
        var failure = new FailEventWrite(EventKind.Approved);
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(failure); using var inspector = WorkflowDatabase.Client(factory); using var supervisor = WorkflowDatabase.Client(factory);
        await database.LoginAsync(inspector); await database.LoginAsync(supervisor, true);
        var created = await WorkflowDatabase.CreateInspectionAsync(inspector); failure.Enabled = true;
        using var response = await supervisor.PostAsJsonAsync($"/api/inspections/{created.Id}/decision", new { version = 1, decision = "approve", reason = "Fallo de auditoría sintético" });
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode); Assert.True(failure.FirstSQLWriteVisibleInsideTransaction); Assert.True(failure.ForcedFailure);
        await using var fresh = database.NewContext(); var row = await fresh.Inspections.SingleAsync();
        Assert.Equal(InspectionState.Pending, row.State); Assert.Equal(1, row.Version);
        Assert.Single(await fresh.InspectionEvents.ToArrayAsync());
    }
    [Fact]
    public async Task Two_distinct_supervisors_start_together_cross_a_bounded_save_barrier_and_persist_one_decision()
    {
        var barrier = new DecisionSaveBarrier();
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(barrier);
        using var inspector = WorkflowDatabase.Client(factory); using var a = WorkflowDatabase.Client(factory); using var b = WorkflowDatabase.Client(factory);
        await database.LoginAsync(inspector); var created = await WorkflowDatabase.CreateInspectionAsync(inspector);
        var emailB = "supervisor-" + Guid.NewGuid().ToString("N") + "@demo.invalid";
        var passwordB = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)) + "aA1!";
        Guid actorB;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser { Email = emailB, UserName = emailB, EmailConfirmed = true, LockoutEnabled = true }; actorB = user.Id;
            Assert.True((await users.CreateAsync(user, passwordB)).Succeeded); Assert.True((await users.AddToRoleAsync(user, SecuritySetup.Supervisor)).Succeeded);
        }
        await database.LoginAsync(a, true); await database.LoginAsync(b, true, emailB, passwordB);
        var actorA = (await a.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/session/me")).GetProperty("id").GetGuid();
        var openedA = (await a.GetFromJsonAsync<InspectionDetail>($"/api/inspections/{created.Id}"))!;
        var openedB = (await b.GetFromJsonAsync<InspectionDetail>($"/api/inspections/{created.Id}"))!;
        Assert.Equal(1, openedA.Version); Assert.Equal(openedA.Version, openedB.Version);
        barrier.Target = created.Id;
        var requestA = a.PostAsJsonAsync($"/api/inspections/{created.Id}/decision", new { version = openedA.Version, decision = "approve", reason = "Carrera sintética A" });
        var requestB = b.PostAsJsonAsync($"/api/inspections/{created.Id}/decision", new { version = openedB.Version, decision = "reject", reason = "Carrera sintética B" });
        var responses = await Task.WhenAll(requestA, requestB).WaitAsync(TimeSpan.FromSeconds(20));
        try
        {
            Assert.Equal(2, barrier.Arrivals); Assert.Single(responses, x => x.StatusCode == HttpStatusCode.OK);
            var conflict = Assert.Single(responses, x => x.StatusCode == HttpStatusCode.Conflict);
            Assert.Equal("application/problem+json", conflict.Content.Headers.ContentType?.MediaType);
            Assert.Equal(409, (await conflict.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("status").GetInt32());
            await using var fresh = database.NewContext(); var row = await fresh.Inspections.SingleAsync(); var events = await fresh.InspectionEvents.ToArrayAsync();
            Assert.Equal(2, row.Version); Assert.Equal(2, events.Length);
            var decision = Assert.Single(events, x => x.Kind is EventKind.Approved or EventKind.Rejected);
            var wonB = responses[1].StatusCode == HttpStatusCode.OK;
            Assert.Equal(wonB ? InspectionState.Rejected : InspectionState.Approved, row.State);
            Assert.Equal(wonB ? EventKind.Rejected : EventKind.Approved, decision.Kind);
            Assert.Equal(wonB ? "Carrera sintética B" : "Carrera sintética A", decision.Note);
            Assert.Equal(wonB ? actorB : actorA, decision.ActorId);
        }
        finally { foreach (var response in responses) response.Dispose(); }
    }
    [Fact]
    public async Task Decision_requires_CSRF_valid_fields_current_version_and_no_actor_override()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(); using var inspector = WorkflowDatabase.Client(factory); using var supervisor = WorkflowDatabase.Client(factory);
        await database.LoginAsync(inspector); await database.LoginAsync(supervisor, true); var created = await WorkflowDatabase.CreateInspectionAsync(inspector);
        supervisor.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        using var csrf = await supervisor.PostAsJsonAsync($"/api/inspections/{created.Id}/decision", new { version = 1, decision = "approve", reason = "Synthetic" }); Assert.Equal(HttpStatusCode.BadRequest, csrf.StatusCode);
        await WorkflowDatabase.TokenAsync(supervisor);
        using var fields = await supervisor.PostAsJsonAsync($"/api/inspections/{created.Id}/decision", new { version = 0, decision = "other", reason = " " });
        Assert.Equal(HttpStatusCode.BadRequest, fields.StatusCode);
        var problem = (await fields.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("errors");
        foreach (var field in new[] { "version", "decision", "reason" }) Assert.True(problem.TryGetProperty(field, out _));
        using var forged = await supervisor.PostAsJsonAsync($"/api/inspections/{created.Id}/decision", new { version = 1, decision = "approve", reason = "Synthetic", actorId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        using var stale = await supervisor.PostAsJsonAsync($"/api/inspections/{created.Id}/decision", new { version = 9999, decision = "approve", reason = "Synthetic" }); Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var missing = await supervisor.PostAsJsonAsync($"/api/inspections/{Guid.NewGuid()}/decision", new { version = 1, decision = "approve", reason = "Synthetic" }); Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        await using var fresh = database.NewContext(); Assert.Equal(1, (await fresh.Inspections.SingleAsync()).Version); Assert.Single(await fresh.InspectionEvents.ToArrayAsync());
    }
}
internal sealed class DecisionSaveBarrier : SaveChangesInterceptor
{
    private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int arrivals;
    public Guid Target { get; set; }
    public int Arrivals => Volatile.Read(ref arrivals);
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (Target != Guid.Empty && data.Context!.ChangeTracker.Entries<Inspection>().Any(x => x.State == EntityState.Modified && x.Entity.Id == Target))
        {
            if (Interlocked.Increment(ref arrivals) == 2) release.TrySetResult();
            await release.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
        }
        return result;
    }
}
