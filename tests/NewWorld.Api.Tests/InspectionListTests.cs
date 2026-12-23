using Xunit.Abstractions;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NewWorld.Api.Inspections;
using NewWorld.Api.Models;
namespace NewWorld.Api.Tests;
[Collection("Postgres")]
public sealed class InspectionListTests(PostgresFixture postgres, ITestOutputHelper output)
{
    private static readonly DateTimeOffset Day = new(2026, 12, 10, 0, 0, 0, TimeSpan.Zero);
    private static Guid Id(int index) => Guid.Parse($"00000000-0000-4000-8000-{index:D12}");
    private static async Task Seed(WorkflowDatabase database, Guid actor, int start, int count, bool tied = false)
    {
        await using var db = database.NewContext();
        for (var index = start; index < start + count; index++)
        {
            var inspection = new Inspection
            {
                Id = Id(index), Vin = (index % 2 == 0 ? "ZZZAAAAA1A" : "1HGZZZAA8T") + index.ToString("D7"),
                CreatedById = actor, CreatedAt = tied ? Day : Day.AddHours(index), State = (InspectionState)(index % 3),
                Observations = "Preparación sintética exclusiva de test.", Differences = "Sin cotejo físico en esta fixture.", DocumentYear = 2020
            };
            db.Inspections.Add(inspection);
            db.InspectionEvents.Add(new InspectionEvent { InspectionId = inspection.Id, ActorId = actor, OccurredAt = inspection.CreatedAt, Kind = EventKind.Created, Note = "Fixture sintética de listado." });
        }
        await db.SaveChangesAsync();
    }
    private static async Task<Guid> Actor(HttpClient client) => (await client.GetFromJsonAsync<JsonElement>("/api/session/me")).GetProperty("id").GetGuid();
    [Fact]
    public async Task Actual_endpoint_returns_1_and_50_rows_with_the_same_two_SQL_commands_and_one_user_join()
    {
        var counter = new ListingCommandCounter();
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(counter); using var client = WorkflowDatabase.Client(factory);
        await database.LoginAsync(client); var actor = await Actor(client);
        await Seed(database, actor, 1, 1);
        counter.Begin(); var one = (await client.GetFromJsonAsync<InspectionPage>("/api/inspections?pageSize=50"))!; var commands1 = counter.End();
        Assert.Single(one.Items); Assert.Equal(1, one.Total); Assert.Equal("inspector@demo.invalid", one.Items[0].CreatedByEmail);
        await Seed(database, actor, 2, 49);
        counter.Begin(); var fifty = (await client.GetFromJsonAsync<InspectionPage>("/api/inspections?pageSize=50"))!; var commands50 = counter.End();
        Assert.Equal(50, fifty.Items.Length); Assert.Equal(50, fifty.Total); Assert.Equal(50, fifty.Items.Select(x => x.Id).Distinct().Count());
        Assert.All(fifty.Items, x => Assert.Equal("inspector@demo.invalid", x.CreatedByEmail));
        Assert.Equal(commands1.Length, commands50.Length); Assert.Equal(2, commands50.Length);
        Assert.Contains("COUNT", commands50[0], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("JOIN", commands50[1], StringComparison.OrdinalIgnoreCase); Assert.Contains("LIMIT", commands50[1], StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("VinReportJson", commands50[1]); Assert.DoesNotContain("Observations", commands50[1]);
        output.WriteLine(JsonSerializer.Serialize(new { actualRowsOne = one.Items.Length, actualRowsFifty = fifty.Items.Length, commandsForOne = commands1.Length, commandsForFifty = commands50.Length, sqlForFifty = commands50 }));
    }
    [Theory]
    [InlineData("oldest")]
    [InlineData("newest")]
    public async Task Equal_timestamps_span_pages_without_duplicates_or_gaps_using_unique_ID_tiebreaker(string sort)
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(); using var client = WorkflowDatabase.Client(factory); await database.LoginAsync(client);
        await Seed(database, await Actor(client), 1, 55, tied: true);
        var all = new List<Guid>();
        for (var page = 1; page <= 3; page++)
        {
            var result = (await client.GetFromJsonAsync<InspectionPage>($"/api/inspections?page={page}&pageSize=20&sort={sort}"))!;
            Assert.Equal(55, result.Total); Assert.Equal(3, result.TotalPages); Assert.Equal(page, result.Page);
            Assert.Equal(page == 3 ? 15 : 20, result.Items.Length); Assert.All(result.Items, item => Assert.Equal(Day, item.CreatedAt));
            all.AddRange(result.Items.Select(x => x.Id));
        }
        var expected = Enumerable.Range(1, 55).Select(Id); if (sort == "newest") expected = expected.Reverse();
        Assert.Equal(expected, all); Assert.Equal(55, all.Distinct().Count());
    }
    [Fact]
    public async Task Both_roles_can_filter_normalized_partial_VIN_state_and_inclusive_UTC_dates_with_server_order_and_paging()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(); using var inspector = WorkflowDatabase.Client(factory); await database.LoginAsync(inspector);
        await Seed(database, await Actor(inspector), 1, 72);
        using var supervisor = WorkflowDatabase.Client(factory); await database.LoginAsync(supervisor, true);
        foreach (var client in new[] { inspector, supervisor })
        {
            using var response = await client.GetAsync("/api/inspections?vin=%20zzzaaaa%20&state=pending&from=2026-12-11&to=2026-12-11&sort=oldest&pageSize=2&page=2");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
            var page = (await response.Content.ReadFromJsonAsync<InspectionPage>())!;
            Assert.Equal(4, page.Total); Assert.Equal(2, page.TotalPages); Assert.Equal(new[] { Id(36), Id(42) }, page.Items.Select(x => x.Id));
            Assert.All(page.Items, x => Assert.Equal("Pending", x.State));
        }
        var latest = (await inspector.GetFromJsonAsync<InspectionPage>("/api/inspections?pageSize=2"))!;
        Assert.Equal(new[] { Id(72), Id(71) }, latest.Items.Select(x => x.Id));
        var none = (await inspector.GetFromJsonAsync<InspectionPage>("/api/inspections?vin=9999999"))!;
        Assert.Empty(none.Items); Assert.Equal(0, none.Total); Assert.Equal(0, none.TotalPages);
        var beyond = (await inspector.GetFromJsonAsync<InspectionPage>("/api/inspections?page=100000&pageSize=50"))!;
        Assert.Empty(beyond.Items); Assert.Equal(72, beyond.Total);
    }
    [Fact]
    public async Task Date_boundary_includes_last_microsecond_of_to_day_and_excludes_next_midnight()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(); using var client = WorkflowDatabase.Client(factory); await database.LoginAsync(client);
        await Seed(database, await Actor(client), 1, 3);
        await using (var db = database.NewContext())
        {
            var records = await db.Inspections.OrderBy(x => x.Id).ToArrayAsync();
            records[0].CreatedAt = Day.AddTicks(-10); records[1].CreatedAt = Day.AddDays(1).AddTicks(-10); records[2].CreatedAt = Day.AddDays(1);
            await db.SaveChangesAsync();
        }
        var page = (await client.GetFromJsonAsync<InspectionPage>("/api/inspections?from=2026-12-10&to=2026-12-10"))!;
        Assert.Equal(Id(2), Assert.Single(page.Items).Id);
    }
    [Theory]
    [InlineData("vin=I", "vin")]
    [InlineData("vin=AAAAAAAAAAAAAAAAAA", "vin")]
    [InlineData("vin=%EF%BC%A1", "vin")]
    [InlineData("vin=%C5%BF", "vin")]
    [InlineData("state=0", "state")]
    [InlineData("state=Other", "state")]
    [InlineData("from=2026-02-30", "from")]
    [InlineData("to=2026-12-22T00%3A00%3A00Z", "to")]
    [InlineData("from=2026-12-12&to=2026-12-11", "to")]
    [InlineData("page=0", "page")]
    [InlineData("page=100001", "page")]
    [InlineData("page=99999999999999999999", "page")]
    [InlineData("pageSize=51", "pageSize")]
    [InlineData("pageSize=0", "pageSize")]
    [InlineData("pageSize=", "pageSize")]
    [InlineData("sort=DROP", "sort")]
    [InlineData("state=Pending&state=Approved", "state")]
    [InlineData("sort=newest&sort=oldest", "sort")]
    [InlineData("unknown=true", "query")]
    public async Task Invalid_query_returns_field_Problem_Details_without_list_SQL(string query, string field)
    {
        var counter = new ListingCommandCounter();
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(counter); using var client = WorkflowDatabase.Client(factory); await database.LoginAsync(client);
        counter.Begin(); using var response = await client.GetAsync("/api/inspections?" + query); var commands = counter.End();
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("errors").TryGetProperty(field, out _)); Assert.Equal("/api/inspections", body.GetProperty("instance").GetString());
        Assert.True(body.TryGetProperty("traceId", out _)); Assert.Empty(commands);
    }
    [Fact]
    public async Task Listing_requires_authentication_and_empty_result_has_bounded_default_contract()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(); using var client = WorkflowDatabase.Client(factory);
        using var denied = await client.GetAsync("/api/inspections"); Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        Assert.Equal("application/problem+json", denied.Content.Headers.ContentType?.MediaType);
        await database.LoginAsync(client);
        var result = (await client.GetFromJsonAsync<InspectionPage>("/api/inspections"))!;
        Assert.Empty(result.Items); Assert.Equal(0, result.Total); Assert.Equal(1, result.Page); Assert.Equal(20, result.PageSize); Assert.Equal(0, result.TotalPages);
    }
}
// Start at the first tagged list command, after preparation and cookie authentication.
// Count EVERY subsequent EF command (including untagged per-row queries), not just tagged SQL.
internal sealed class ListingCommandCounter : DbCommandInterceptor
{
    private readonly List<string> commands = [];
    private bool armed, recording;
    public void Begin() { commands.Clear(); armed = true; recording = false; }
    public string[] End() { armed = false; recording = false; return commands.ToArray(); }
    private void Capture(DbCommand command)
    {
        if (!armed || (!recording && !command.CommandText.Contains("InspectionList.Count", StringComparison.Ordinal))) return;
        recording = true; commands.Add(command.CommandText);
    }
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData data, InterceptionResult<DbDataReader> result, CancellationToken token = default) { Capture(command); return ValueTask.FromResult(result); }
    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData data, InterceptionResult<DbDataReader> result) { Capture(command); return result; }
    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command, CommandEventData data, InterceptionResult<object> result, CancellationToken token = default) { Capture(command); return ValueTask.FromResult(result); }
    public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData data, InterceptionResult<object> result) { Capture(command); return result; }
    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData data, InterceptionResult<int> result, CancellationToken token = default) { Capture(command); return ValueTask.FromResult(result); }
    public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData data, InterceptionResult<int> result) { Capture(command); return result; }
}
