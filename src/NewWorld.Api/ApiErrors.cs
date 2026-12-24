using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
namespace NewWorld.Api;
public sealed class ApiErrors : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var bad = exception as BadHttpRequestException;
        var unavailable = false;
        for (Exception? cause = exception; cause is not null; cause = cause.InnerException)
            if (cause is Npgsql.NpgsqlException { IsTransient: true }) unavailable = true;
        var status = bad?.StatusCode ?? (unavailable ? 503 : 500);
        ProblemDetails problem = bad is null ? new ProblemDetails() : new HttpValidationProblemDetails(
            new Dictionary<string, string[]> { ["body"] = ["Enviá JSON válido con los campos y tipos requeridos."] });
        problem.Status = status; problem.Instance = context.Request.Path;
        problem.Title = bad is null ? "No se pudo completar la solicitud." : "Solicitud inválida.";
        if (unavailable)
        {
            problem.Title = "Base de datos temporalmente no disponible.";
            problem.Detail = "Volvé a intentar una consulta o el ingreso. Si estabas guardando, consultá el historial antes de repetir el envío; no se pudo confirmar su resultado.";
        }
        problem.Extensions["traceId"] = context.TraceIdentifier;
        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(problem, problem.GetType(), options: null,
            contentType: "application/problem+json", cancellationToken: cancellationToken);
        return true;
    }
}
