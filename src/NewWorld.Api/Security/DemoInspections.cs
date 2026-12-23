using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NewWorld.Api.Data;
using NewWorld.Api.Inspections;
using NewWorld.Api.Models;
using NewWorld.Api.Vin;
namespace NewWorld.Api.Security;
public static class DemoInspections
{
    public const string BatchId = "inspection-examples-v1";
    public static async Task SeedAsync(IServiceProvider services)
    {
        if (!services.GetRequiredService<IHostEnvironment>().IsEnvironment("Demo") ||
            !services.GetRequiredService<IConfiguration>().GetValue<bool>("Demo:SeedInspections"))
            throw new InvalidOperationException("Inspection examples require the Demo environment and explicit Demo:SeedInspections flag.");
        var db = services.GetRequiredService<AppDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // Serialize startup of this demo batch; the marker and all domain writes commit together.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(6062201)");
        if (await db.DemoSeedRuns.AnyAsync(x => x.Id == BatchId)) { await transaction.CommitAsync(); return; }
        var users = services.GetRequiredService<UserManager<AppUser>>();
        var inspector = await users.FindByEmailAsync(DemoAccounts.InspectorEmail);
        var supervisor = await users.FindByEmailAsync(DemoAccounts.SupervisorEmail);
        if (inspector is null || supervisor is null || !await users.IsInRoleAsync(inspector, SecuritySetup.Inspector) ||
            !await users.IsInRoleAsync(supervisor, SecuritySetup.Supervisor))
            throw new InvalidOperationException("Create both reserved demo accounts with their server roles before inspection examples.");
        var decoder = services.GetRequiredService<VinDecoder>();
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        var createdAt = now.AddMinutes(-10); var resolvedAt = now.AddMinutes(-5);
        string CheckedVin(int suffix)
        {
            var candidate = $"1HGZZZAA0TZ00000{suffix}";
            var initial = decoder.Decode(new(candidate, "us-light-1980-2039"));
            return candidate[..8] + initial.Report!.CheckDigit.Expected + candidate[9..];
        }
        var examples = new[]
        {
            new Example("1HGZZZAA8TZ000001", "us-light-1980-2039", 2020, InspectionState.Pending, "Año documental 2020 frente a año condicional 2026: requiere cotejo."),
            new Example(CheckedVin(2), "us-light-1980-2039", 2026, InspectionState.Approved, "Sin diferencias declaradas en este ejercicio; no certifica autenticidad."),
            new Example(CheckedVin(3), "us-light-1980-2039", 2020, InspectionState.Rejected, "Año documental diferente: falta aclaración en la documentación ficticia."),
            new Example("ZZZAAAAA1AA000001", "unspecified", 2020, InspectionState.Pending, "WMI fuera del catálogo limitado; año sin resolver. Desconocido no equivale a inválido."),
            new Example("1HGZZZAA0TZ000001", "us-light-1980-2039", 2026, InspectionState.Pending, "Dígito discrepante bajo el contexto US declarado: requiere cotejo."),
            new Example(CheckedVin(4), "us", 2026, InspectionState.Pending, "Año cíclico con dos candidatos; no se fuerza una conclusión.")
        };
        var rows = new List<(Inspection Row, Example Example)>();
        foreach (var example in examples)
        {
            var decoded = decoder.Decode(new(example.Vin, example.Profile));
            if (decoded.Errors.Count != 0) throw new InvalidOperationException("Invalid synthetic inspection definition.");
            var report = DocumentComparison.AddYearFinding(decoded.Report!, example.Year);
            var row = new Inspection
            {
                Vin = report.Vin, DecodeProfile = report.Profile, DocumentYear = example.Year,
                DocumentManufacturer = "Documento sintético de práctica", DocumentCountry = "Procedencia documental ficticia",
                Observations = "DEMO: datos y horarios sintéticos de práctica. No representan un vehículo inspeccionado.", Differences = example.Differences,
                CreatedById = inspector.Id, CreatedAt = createdAt, State = InspectionState.Pending,
                VinReportJson = JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            };
            db.Inspections.Add(row); rows.Add((row, example));
        }
        await db.SaveChangesAsync();
        foreach (var (row, _) in rows) db.InspectionEvents.Add(new InspectionEvent
        { InspectionId = row.Id, ActorId = inspector.Id, OccurredAt = createdAt, Kind = EventKind.Created, Note = "DEMO: registro sintético de práctica." });
        await db.SaveChangesAsync();
        foreach (var (row, example) in rows.Where(x => x.Example.State != InspectionState.Pending)) row.State = example.State;
        await db.SaveChangesAsync();
        foreach (var (row, _) in rows.Where(x => x.Example.State != InspectionState.Pending)) db.InspectionEvents.Add(new InspectionEvent
        {
            InspectionId = row.Id, ActorId = supervisor.Id, OccurredAt = resolvedAt,
            Kind = row.State == InspectionState.Approved ? EventKind.Approved : EventKind.Rejected,
            Note = row.State == InspectionState.Approved ? "DEMO: revisión de práctica aprobada; no es certificado de autenticidad." : "DEMO: se rechaza la revisión por falta de aclaración documental ficticia."
        });
        db.DemoSeedRuns.Add(new DemoSeedRun { Id = BatchId, CompletedAt = now });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }
    private sealed record Example(string Vin, string Profile, int Year, InspectionState State, string Differences);
}
