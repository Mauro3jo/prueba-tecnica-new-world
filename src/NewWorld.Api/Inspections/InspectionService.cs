using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NewWorld.Api.Data;
using NewWorld.Api.Models;
using NewWorld.Api.Vin;
namespace NewWorld.Api.Inspections;
public sealed class InspectionService(AppDbContext db, TimeProvider time)
{
    private static readonly JsonSerializerOptions SnapshotJson = new(JsonSerializerDefaults.Web);
    public async Task<InspectionMutation> CreateAsync(CreateInspectionInput input, VinReport report, Guid actor, CancellationToken token, Guid? requestKey = null)
    {
        report = DocumentComparison.AddYearFinding(report, input.DocumentYear);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        string? fingerprint = null;
        if (requestKey.HasValue)
        {
            var normalized = new CreateInspectionInput(report.Vin, report.Profile, report.CheckDigit.Basis,
                input.DocumentManufacturer?.Trim() ?? "", input.DocumentCountry?.Trim() ?? "", input.DocumentYear, input.Observations!.Trim(), input.Differences!.Trim());
            fingerprint = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(normalized, SnapshotJson)));
            var lockBytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(actor.ToString("D") + requestKey.Value.ToString("D")));
            var lockId = System.Buffers.Binary.BinaryPrimitives.ReadInt64BigEndian(lockBytes);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({lockId})", token);
            var prior = await db.CreationAttempts.AsNoTracking().SingleOrDefaultAsync(x => x.ActorId == actor && x.Key == requestKey.Value, token);
            if (prior is not null)
            {
                if (prior.PayloadHash != fingerprint) throw new IdempotencyConflictException();
                await transaction.CommitAsync(token);
                return new(prior.InspectionId, "Pending", 1); // Replay the creation acknowledgement; GET returns current state.
            }
        }
        var created = new Inspection
        {
            Vin = report.Vin, DecodeProfile = report.Profile, NonApplicabilityBasis = report.CheckDigit.Basis ?? "",
            DocumentManufacturer = input.DocumentManufacturer?.Trim() ?? "", DocumentCountry = input.DocumentCountry?.Trim() ?? "",
            DocumentYear = input.DocumentYear, Observations = input.Observations!.Trim(), Differences = input.Differences!.Trim(),
            VinReportJson = JsonSerializer.Serialize(report, SnapshotJson), CreatedById = actor, CreatedAt = time.GetUtcNow(),
            State = InspectionState.Pending
        };
        db.Inspections.Add(created);
        await db.SaveChangesAsync(token);
        db.InspectionEvents.Add(new InspectionEvent
        {
            InspectionId = created.Id, ActorId = actor, Kind = EventKind.Created,
            Note = "Inspección registrada con datos documentales y cotejo declarado.", OccurredAt = created.CreatedAt
        });
        if (requestKey.HasValue) db.CreationAttempts.Add(new CreationAttempt { ActorId = actor, Key = requestKey.Value, PayloadHash = fingerprint!, InspectionId = created.Id });
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return new(created.Id, created.State.ToString(), created.Version);
    }
    public async Task<InspectionMutation?> DecideAsync(Guid id, DecisionInput input, Guid actor, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var item = await db.Inspections.SingleOrDefaultAsync(x => x.Id == id, token);
        if (item is null) return null;
        if (item.Version != input.Version || item.State != InspectionState.Pending) throw new InspectionConflictException();
        item.State = input.Decision!.Trim().Equals("approve", StringComparison.OrdinalIgnoreCase) ? InspectionState.Approved : InspectionState.Rejected;
        try
        {
            await db.SaveChangesAsync(token);
            db.InspectionEvents.Add(new InspectionEvent
            {
                InspectionId = id, ActorId = actor, Kind = item.State == InspectionState.Approved ? EventKind.Approved : EventKind.Rejected,
                Note = input.Reason!.Trim(), OccurredAt = time.GetUtcNow()
            });
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }
        catch (DbUpdateConcurrencyException) { throw new InspectionConflictException(); }
        return new(id, item.State.ToString(), item.Version);
    }
    public async Task<InspectionDetail?> DetailAsync(Guid id, CancellationToken token)
    {
        await using var snapshot = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, token);
        var item = await (from inspection in db.Inspections.AsNoTracking()
                          join user in db.Users.AsNoTracking() on inspection.CreatedById equals user.Id
                          where inspection.Id == id
                          select new { Inspection = inspection, user.Email }).TagWith("InspectionDetail.Record").SingleOrDefaultAsync(token);
        if (item is null) return null;
        var events = await (from entry in db.InspectionEvents.AsNoTracking()
                            join user in db.Users.AsNoTracking() on entry.ActorId equals user.Id
                            where entry.InspectionId == id
                            orderby entry.Kind == EventKind.Created ? 0 : 1, entry.OccurredAt, entry.Id
                            select new InspectionHistoryItem(entry.Id, entry.Kind.ToString(), entry.Note, entry.OccurredAt, entry.ActorId, user.Email)).TagWith("InspectionDetail.Events").ToArrayAsync(token);
        var value = item.Inspection;
        var report = value.VinReportJson is null ? null : JsonSerializer.Deserialize<VinReport>(value.VinReportJson, SnapshotJson);
        await snapshot.CommitAsync(token);
        return new(value.Id, value.Vin, value.DecodeProfile, value.NonApplicabilityBasis, value.DocumentManufacturer, value.DocumentCountry,
            value.DocumentYear, value.Observations, value.Differences, value.State.ToString(), value.Version, value.CreatedAt,
            value.CreatedById, item.Email, report, events);
    }
}

public sealed class IdempotencyConflictException : Exception;
