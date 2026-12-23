using Microsoft.AspNetCore.Antiforgery;
using NewWorld.Api.Security;
namespace NewWorld.Api.Vin;
public static class VinEndpoints
{
    public static void MapVinQuery(this WebApplication app)
    {
        app.MapPost("/api/vin/decode", async (VinInput input, VinDecoder decoder, HttpContext context, IAntiforgery csrf) =>
        {
            try { await csrf.ValidateRequestAsync(context); }
            catch (AntiforgeryValidationException)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["csrf"] = ["Actualizá el token de sesión e intentá otra vez."] });
            }
            var outcome = decoder.Decode(input);
            return outcome.Report is null ? (IResult)Results.ValidationProblem(outcome.Errors, title: "Revisá los campos de la consulta.") : Results.Ok(outcome.Report);
        }).RequireAuthorization(SecuritySetup.Members);
    }
}
