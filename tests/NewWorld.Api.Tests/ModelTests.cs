using Microsoft.EntityFrameworkCore;
using NewWorld.Api.Data;
using NewWorld.Api.Models;

namespace NewWorld.Api.Tests;
[Collection("Postgres")]
public sealed class ModelTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Migration_matches_model_and_is_idempotent_on_PostgreSQL()
    {
        await using var db = postgres.NewContext();
        Assert.Contains("Npgsql", db.Database.ProviderName!);
        var applied = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        Assert.Equal(2, applied.Length);
        Assert.Contains(applied, x => x.EndsWith("InitialIdentityAndInspection", StringComparison.Ordinal));
        Assert.False(db.Database.HasPendingModelChanges());
        await db.Database.MigrateAsync();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }
    [Fact]
    public async Task Version_increments_and_stale_context_is_rejected_by_database()
    {
        var id = await CreateAsync();
        await using var a = postgres.NewContext();
        await using var b = postgres.NewContext();
        var first = await a.Inspections.SingleAsync(x => x.Id == id);
        var stale = await b.Inspections.SingleAsync(x => x.Id == id);
        Assert.Equal(1, first.Version);
        first.Observations = "Synthetic A";
        await a.SaveChangesAsync();
        stale.Observations = "Synthetic B";
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => b.SaveChangesAsync());
        await using var fresh = postgres.NewContext();
        var actual = await fresh.Inspections.AsNoTracking().SingleAsync(x => x.Id == id);
        Assert.Equal(2, actual.Version);
        Assert.Equal("Synthetic A", actual.Observations);
    }
    [Theory]
    [InlineData("SHORT", InspectionState.Pending)]
    [InlineData("SYNTHETICVIN00001", (InspectionState)999)]
    public async Task Database_rejects_invalid_length_or_state(string vin, InspectionState state)
    {
        await using var db = postgres.NewContext();
        var actor = new AppUser { UserName = "synthetic-" + Guid.NewGuid() };
        db.Users.Add(actor); await db.SaveChangesAsync();
        db.Inspections.Add(new Inspection { Vin = vin, State = state, CreatedById = actor.Id });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
    [Fact]
    public async Task History_foreign_keys_and_positive_version_are_enforced_in_fresh_contexts()
    {
        var id = await CreateAsync();
        Guid actor;
        await using (var db = postgres.NewContext())
        {
            actor = await db.Inspections.Where(x => x.Id == id).Select(x => x.CreatedById).SingleAsync();
            db.InspectionEvents.Add(new InspectionEvent { InspectionId = id, ActorId = actor, Kind = EventKind.Created });
            await db.SaveChangesAsync();
        }
        await using (var fresh = postgres.NewContext())
        {
            fresh.Inspections.Remove(await fresh.Inspections.SingleAsync(x => x.Id == id));
            await Assert.ThrowsAsync<DbUpdateException>(() => fresh.SaveChangesAsync());
        }
        await using (var fresh = postgres.NewContext())
        {
            fresh.InspectionEvents.Add(new InspectionEvent { InspectionId = Guid.NewGuid(), ActorId = actor });
            await Assert.ThrowsAsync<DbUpdateException>(() => fresh.SaveChangesAsync());
        }
        await using (var fresh = postgres.NewContext())
        {
            fresh.InspectionEvents.Add(new InspectionEvent { InspectionId = id, ActorId = Guid.NewGuid() });
            await Assert.ThrowsAsync<DbUpdateException>(() => fresh.SaveChangesAsync());
        }
        await using (var fresh = postgres.NewContext())
        {
            await Assert.ThrowsAsync<Npgsql.PostgresException>(() => fresh.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"Inspections\" SET \"Version\" = 0 WHERE \"Id\" = {id}"));
            Assert.True(await fresh.Inspections.AnyAsync(x => x.Id == id));
        }
    }
    private async Task<Guid> CreateAsync()
    {
        await using var db = postgres.NewContext();
        var actor = new AppUser { UserName = "synthetic-" + Guid.NewGuid() };
        db.Users.Add(actor);
        var inspection = new Inspection { Vin = "SYNTHETICVIN00001", CreatedById = actor.Id };
        db.Inspections.Add(inspection);
        await db.SaveChangesAsync();
        return inspection.Id;
    }
}
