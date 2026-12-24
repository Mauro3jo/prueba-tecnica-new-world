using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using NewWorld.Api.Security;
using NewWorld.Api.Vin;
namespace NewWorld.Api.Inspections;
public static class InspectionEndpoints
{
    public static void MapInspectionWorkflow(this WebApplication app)
    {
        var group = app.MapGroup("/api/inspections").RequireAuthorization(SecuritySetup.Members);
        group.MapGet("", ListAsync);
        group.MapPost("", CreateAsync).RequireAuthorization(SecuritySetup.Inspector);
        group.MapGet("/{id}", DetailAsync);
        group.MapPost("/{id}/decision", DecideAsync).RequireAuthorization(SecuritySetup.Supervisor);
    }
    private static async Task<IResult> ListAsync(HttpContext context, InspectionListService service, CancellationToken token)
    {
        var parsed = InspectionListQuery.Parse(context.Request.Query);
        if (parsed.Errors.Count > 0) return Results.ValidationProblem(parsed.Errors, title: "Revisá los filtros del historial.");
        return Results.Ok(await service.ListAsync(parsed.Query!, token));
    }
    private static async Task<IResult> CreateAsync(CreateInspectionInput input, HttpContext context, IAntiforgery csrf,
        VinDecoder decoder, InspectionService service, CancellationToken token)
    {
        if (!await ValidCsrf(context, csrf)) return CsrfError();
        if (!Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor)) return Results.Unauthorized();
        var decoded = decoder.Decode(new(input.Vin, input.Profile, input.NonApplicabilityBasis));
        var errors = decoded.Errors;
        if (input.DocumentManufacturer?.Trim().Length > 160) errors["documentManufacturer"] = ["Usá hasta 160 caracteres."];
        if (input.DocumentCountry?.Trim().Length > 100) errors["documentCountry"] = ["Usá hasta 100 caracteres."];
        if (input.DocumentYear is < 1000 or > 9999) errors["documentYear"] = ["Indicá un año documental de cuatro cifras o dejalo sin informar."];
        if (string.IsNullOrWhiteSpace(input.Observations) || input.Observations.Trim().Length > 2000)
            errors["observations"] = ["Registrá observaciones de hasta 2000 caracteres."];
        if (string.IsNullOrWhiteSpace(input.Differences) || input.Differences.Trim().Length > 2000)
            errors["differences"] = ["Describí diferencias o su ausencia explícita, hasta 2000 caracteres."];
        if (errors.Count > 0) return Results.ValidationProblem(errors, title: "Revisá los datos de la inspección.");
        Guid? requestKey = null;
        if (context.Request.Headers.TryGetValue("Idempotency-Key", out var header))
        {
            if (header.Count != 1 || !Guid.TryParseExact(header.ToString(), "D", out var key) || key == Guid.Empty)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["idempotencyKey"] = ["Usá un UUID no vacío por intento de alta."] });
            requestKey = key;
        }
        try
        {
            var result = await service.CreateAsync(input, decoded.Report!, actor, token, requestKey);
            return Results.Created($"/api/inspections/{result.Id}", result);
        }
        catch (IdempotencyConflictException)
        { return Results.Problem(statusCode: 409, title: "El intento de alta ya se usó con otros datos.", detail: "Conservá la clave para repetir el mismo envío; usá una nueva para una inspección distinta."); }
    }
    private static async Task<IResult> DetailAsync(string id, InspectionService service, CancellationToken token)
    {
        if (!Guid.TryParse(id, out var parsed)) return IdError();
        var item = await service.DetailAsync(parsed, token);
        return item is null ? Missing() : Results.Ok(item);
    }
    private static async Task<IResult> DecideAsync(string id, DecisionInput input, HttpContext context, IAntiforgery csrf,
        InspectionService service, CancellationToken token)
    {
        if (!await ValidCsrf(context, csrf)) return CsrfError();
        if (!Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor)) return Results.Unauthorized();
        if (!Guid.TryParse(id, out var parsed)) return IdError();
        var errors = new Dictionary<string, string[]>();
        if (input.Version < 1) errors["version"] = ["Enviá la versión que abriste."];
        if (input.Decision?.Trim().ToLowerInvariant() is not ("approve" or "reject")) errors["decision"] = ["Elegí approve o reject."];
        if (string.IsNullOrWhiteSpace(input.Reason) || input.Reason.Trim().Length > 2000) errors["reason"] = ["Explicá el motivo, hasta 2000 caracteres."];
        if (errors.Count > 0) return Results.ValidationProblem(errors, title: "Revisá la decisión.");
        try
        {
            var result = await service.DecideAsync(parsed, input, actor, token);
            return result is null ? Missing() : Results.Ok(result);
        }
        catch (InspectionConflictException)
        {
            return Results.Problem(statusCode: 409, title: "La inspección ya cambió o fue resuelta.",
                detail: "No se guardó tu decisión. Actualizá el detalle antes de continuar.");
        }
    }
    private static IResult IdError() => Results.ValidationProblem(new Dictionary<string, string[]> { ["id"] = ["Indicá un ID de inspección válido."] });
    private static IResult Missing() => Results.Problem(statusCode: 404, title: "Inspección no encontrada.");
    private static IResult CsrfError() => Results.ValidationProblem(new Dictionary<string, string[]> { ["csrf"] = ["Actualizá el token de sesión."] });
    private static async Task<bool> ValidCsrf(HttpContext context, IAntiforgery csrf)
    { try { await csrf.ValidateRequestAsync(context); return true; } catch (AntiforgeryValidationException) { return false; } }
}
