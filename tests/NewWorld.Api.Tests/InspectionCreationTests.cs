using System.Data;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using NewWorld.Api.Inspections;
using NewWorld.Api.Models;
namespace NewWorld.Api.Tests;
[Collection("Postgres")]
public sealed class InspectionCreationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Create_commits_pending_record_snapshot_and_first_event_with_authenticated_actor()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(); using var client = WorkflowDatabase.Client(factory);
        await database.LoginAsync(client);
        var created = await WorkflowDatabase.CreateInspectionAsync(client);
        Assert.Equal("Pending", created.State); Assert.Equal(1, created.Version);
        using var response = await client.GetAsync($"/api/inspections/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        var detail = (await response.Content.ReadFromJsonAsync<InspectionDetail>())!;
        Assert.Equal(2020, detail.DocumentYear); Assert.Equal(2026, detail.Report!.ModelYear.Year);
        Assert.Contains(detail.Report.Findings, x => x.Code == "DOCUMENT_YEAR_DIFFERENCE");
        Assert.Contains("no certifica", detail.Report.AuthenticityNotice);
        var first = Assert.Single(detail.Events); Assert.Equal("Created", first.Kind);
        Assert.Equal(detail.CreatedById, first.ActorId); Assert.Equal(detail.CreatedAt, first.OccurredAt);
        await using var fresh = database.NewContext();
        Assert.Equal(1, await fresh.Inspections.CountAsync()); Assert.Equal(1, await fresh.InspectionEvents.CountAsync());
        Assert.NotNull((await fresh.Inspections.SingleAsync()).VinReportJson);
    }
    [Fact]
    public async Task History_failure_after_first_SQL_write_rolls_back_both_entire_tables_in_fresh_PostgreSQL_context()
    {
        var failure = new FailEventWrite(EventKind.Created);
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(failure); using var client = WorkflowDatabase.Client(factory);
        await database.LoginAsync(client); failure.Enabled = true;
        using var response = await client.PostAsJsonAsync("/api/inspections", WorkflowDatabase.ValidCreate());
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(failure.FirstSQLWriteVisibleInsideTransaction); Assert.True(failure.ForcedFailure);
        await using var fresh = database.NewContext();
        Assert.Equal(0, await fresh.Inspections.AsNoTracking().CountAsync());
        Assert.Equal(0, await fresh.InspectionEvents.AsNoTracking().CountAsync());
    }
    [Fact]
    public async Task Server_validation_checks_VIN_document_fields_and_requires_explicit_observations_and_differences()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(); using var client = WorkflowDatabase.Client(factory); await database.LoginAsync(client);
        using var response = await client.PostAsJsonAsync("/api/inspections", new
        { vin = "bad", profile = "wrong", documentManufacturer = new string('x', 161), documentCountry = new string('x', 101), documentYear = 99, observations = " ", differences = "" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        foreach (var field in new[] { "vin", "profile", "documentManufacturer", "documentCountry", "documentYear", "observations", "differences" }) Assert.True(errors.TryGetProperty(field, out _));
        await using var fresh = database.NewContext(); Assert.Equal(0, await fresh.Inspections.CountAsync());
    }
    [Fact]
    public async Task Actor_state_version_and_snapshot_are_not_accepted_from_client()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(); using var client = WorkflowDatabase.Client(factory); await database.LoginAsync(client);
        using var response = await client.PostAsJsonAsync("/api/inspections", new
        { vin = "1HGZZZAA8TZ000001", observations = "Synthetic", differences = "Synthetic", actorId = Guid.NewGuid(), state = "Approved", version = 77, vinReportJson = "{}" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").TryGetProperty("body", out _));
        await using var fresh = database.NewContext(); Assert.Equal(0, await fresh.Inspections.CountAsync()); Assert.Equal(0, await fresh.InspectionEvents.CountAsync());
    }
    [Fact]
    public async Task Anonymous_and_missing_CSRF_are_denied_and_Supervisor_cannot_create()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(); using var anonymous = WorkflowDatabase.Client(factory);
        using var denied = await anonymous.PostAsJsonAsync("/api/inspections", WorkflowDatabase.ValidCreate()); Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        using var inspector = WorkflowDatabase.Client(factory); await database.LoginAsync(inspector); inspector.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        using var noToken = await inspector.PostAsJsonAsync("/api/inspections", WorkflowDatabase.ValidCreate()); Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
        using var supervisor = WorkflowDatabase.Client(factory); await database.LoginAsync(supervisor, true);
        using var forbidden = await supervisor.PostAsJsonAsync("/api/inspections", WorkflowDatabase.ValidCreate()); Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        await using var fresh = database.NewContext(); Assert.Equal(0, await fresh.Inspections.CountAsync());
    }
    [Theory]
    [InlineData("unspecified", "UnknownApplicability")]
    [InlineData("declared-not-required", "NotRequiredDeclared")]
    public async Task Unknown_reference_or_unresolved_year_are_preserved_without_an_invalidity_conclusion(string profile, string digitStatus)
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(); using var client = WorkflowDatabase.Client(factory); await database.LoginAsync(client);
        const string basis = "Fundamento documental sintético para ejercicio de no exigencia.";
        using var response = await client.PostAsJsonAsync("/api/inspections", new
        {
            vin = "  zzzaaaaa1aa000001  ", profile, nonApplicabilityBasis = profile == "declared-not-required" ? basis : null,
            documentCountry = "  Procedencia documental ficticia  ", documentYear = 2020,
            observations = "Referencia WMI fuera del catálogo limitado.", differences = "No se puede comparar año ni fabricante con esta referencia."
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<InspectionMutation>())!;
        var detail = (await client.GetFromJsonAsync<InspectionDetail>($"/api/inspections/{created.Id}"))!;
        Assert.Equal("ZZZAAAAA1AA000001", detail.Vin); Assert.Equal("Pending", detail.State);
        Assert.Equal("Procedencia documental ficticia", detail.DocumentCountry);
        Assert.Null(detail.Report!.Manufacturer.Name); Assert.Null(detail.Report.ModelYear.Year);
        Assert.Equal(digitStatus, detail.Report.CheckDigit.Status);
        Assert.Contains(detail.Report.Findings, x => x.Code == "DOCUMENT_YEAR_NOT_COMPARED");
        Assert.DoesNotContain(detail.Report.Findings, x => x.Code == "DOCUMENT_YEAR_DIFFERENCE");
        if (profile == "declared-not-required") Assert.Equal(basis, detail.NonApplicabilityBasis);
    }
    [Fact]
    public async Task Detail_missing_or_invalid_ID_returns_consistent_problems()
    {
        await using var database = await WorkflowDatabase.CreateAsync(postgres.ConnectionString);
        await using var factory = database.Factory(); using var client = WorkflowDatabase.Client(factory); await database.LoginAsync(client);
        using var missing = await client.GetAsync($"/api/inspections/{Guid.NewGuid()}"); Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var invalid = await client.GetAsync("/api/inspections/not-an-id"); Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.True((await invalid.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").TryGetProperty("id", out _));
    }
}
internal sealed class FailEventWrite(EventKind kind) : SaveChangesInterceptor
{
    public bool Enabled { get; set; }
    public bool FirstSQLWriteVisibleInsideTransaction { get; private set; }
    public bool ForcedFailure { get; private set; }
    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data, int result, CancellationToken cancellationToken = default)
    {
        var entry = data.Context!.ChangeTracker.Entries<Inspection>().SingleOrDefault();
        if (Enabled && entry is not null && data.Context.Database.CurrentTransaction is not null)
        {
            await using var command = data.Context.Database.GetDbConnection().CreateCommand();
            command.Transaction = data.Context.Database.CurrentTransaction.GetDbTransaction();
            command.CommandText = "SELECT \"Version\" FROM \"Inspections\" WHERE \"Id\" = @id";
            var parameter = command.CreateParameter(); parameter.ParameterName = "id"; parameter.DbType = DbType.Guid; parameter.Value = entry.Entity.Id; command.Parameters.Add(parameter);
            FirstSQLWriteVisibleInsideTransaction = Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken)) == (kind == EventKind.Created ? 1 : 2);
        }
        return result;
    }
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (Enabled && data.Context!.ChangeTracker.Entries<InspectionEvent>().Any(x => x.State == EntityState.Added && x.Entity.Kind == kind))
        { ForcedFailure = true; throw new InvalidOperationException("Forced test failure between inspection write and history save."); }
        return ValueTask.FromResult(result);
    }
}
