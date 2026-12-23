using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
namespace NewWorld.Api;
public sealed class ApiErrors : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var bad = exception as BadHttpRequestException;
        var status = bad?.StatusCode ?? 500;
        ProblemDetails problem = bad is null ? new ProblemDetails() : new HttpValidationProblemDetails(
            new Dictionary<string, string[]> { ["body"] = ["Enviá JSON válido con los campos y tipos requeridos."] });
        problem.Status = status; problem.Instance = context.Request.Path;
        problem.Title = bad is null ? "No se pudo completar la solicitud." : "Solicitud inválida.";
        problem.Extensions["traceId"] = context.TraceIdentifier;
        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(problem, problem.GetType(), options: null,
            contentType: "application/problem+json", cancellationToken: cancellationToken);
        return true;
    }
}
