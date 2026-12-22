using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NewWorld.Api.Data;
using NewWorld.Api.Models;
using NewWorld.Api.Vin;
namespace NewWorld.Api.Inspections;
public sealed class InspectionService(AppDbContext db, TimeProvider time)
{
    private static readonly JsonSerializerOptions SnapshotJson = new(JsonSerializerDefaults.Web);
    public async Task<InspectionMutation> CreateAsync(CreateInspectionInput input, VinReport report, Guid actor, CancellationToken token)
    {
        if (input.DocumentYear.HasValue)
        {
            var finding = report.ModelYear.Year.HasValue && input.DocumentYear != report.ModelYear.Year
                ? new VinFinding("DOCUMENT_YEAR_DIFFERENCE", $"Año documental declarado {input.DocumentYear} frente a año condicional {report.ModelYear.Year}; requiere cotejo, no prueba adulteración.")
                : report.ModelYear.Year is null ? new VinFinding("DOCUMENT_YEAR_NOT_COMPARED", "No se compara el año documental porque el año VIN no está resuelto en el contexto declarado.") : null;
            if (finding is not null) report = report with { Findings = [.. report.Findings, finding] };
        }
        await using var transaction = await db.Database.BeginTransactionAsync(token);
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
        var item = await (from inspection in db.Inspections.AsNoTracking()
                          join user in db.Users.AsNoTracking() on inspection.CreatedById equals user.Id
                          where inspection.Id == id
                          select new { Inspection = inspection, user.Email }).SingleOrDefaultAsync(token);
        if (item is null) return null;
        var events = await (from entry in db.InspectionEvents.AsNoTracking()
                            join user in db.Users.AsNoTracking() on entry.ActorId equals user.Id
                            where entry.InspectionId == id
                            orderby entry.Kind == EventKind.Created ? 0 : 1, entry.OccurredAt, entry.Id
                            select new InspectionHistoryItem(entry.Id, entry.Kind.ToString(), entry.Note, entry.OccurredAt, entry.ActorId, user.Email)).ToArrayAsync(token);
        var value = item.Inspection;
        var report = value.VinReportJson is null ? null : JsonSerializer.Deserialize<VinReport>(value.VinReportJson, SnapshotJson);
        return new(value.Id, value.Vin, value.DecodeProfile, value.NonApplicabilityBasis, value.DocumentManufacturer, value.DocumentCountry,
            value.DocumentYear, value.Observations, value.Differences, value.State.ToString(), value.Version, value.CreatedAt,
            value.CreatedById, item.Email, report, events);
    }
}
