using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using NewWorld.Api;
using NewWorld.Api.Security;
using NewWorld.Api.Vin;
using NewWorld.Api.Inspections;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks().AddCheck<DatabaseReadiness>("database", tags: ["ready"]);
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    context.ProblemDetails.Instance ??= context.HttpContext.Request.Path;
    context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
});
builder.Services.AddExceptionHandler<ApiErrors>();
builder.Services.Configure<Microsoft.AspNetCore.Routing.RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.AddSessionSecurity();
builder.Services.AddSingleton<WmiCatalog>();
builder.Services.AddSingleton<VinDecoder>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<InspectionService>();
builder.Services.AddScoped<InspectionListService>();
var app = builder.Build();
await DemoAccounts.InitializeAsync(app);
app.UseExceptionHandler();
app.UseStatusCodePages(async context =>
{
    var http = context.HttpContext;
    if (http.Response.StatusCode is 400 or 415)
        await Results.ValidationProblem(new Dictionary<string, string[]> { ["body"] = ["Enviá JSON válido con los tipos requeridos."] },
            statusCode: http.Response.StatusCode, instance: http.Request.Path).ExecuteAsync(http);
    else await Results.Problem(statusCode: http.Response.StatusCode, instance: http.Request.Path).ExecuteAsync(http);
});
app.Use(async (context, next) =>
{
    if ((context.Request.Path == "/api/openapi.json" || context.Request.Path.StartsWithSegments("/api/session") || context.Request.Path.StartsWithSegments("/api/vin") || context.Request.Path.StartsWithSegments("/api/inspections"))) context.Response.Headers.CacheControl = "no-store";
    await next(context);
});
app.UseAuthentication();
app.UseAuthorization();
if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Demo"))
    app.MapGet("/api/openapi.json", () =>
    {
        using var resource = typeof(Program).Assembly.GetManifestResourceStream("newworld.openapi.json")!;
        using var reader = new StreamReader(resource);
        return Results.Text(reader.ReadToEnd(), "application/json");
    }).RequireAuthorization(SecuritySetup.Supervisor);
app.MapSession();
app.MapVinQuery();
app.MapInspectionWorkflow();
app.MapGet("/api/status", () => new { name = "New World API", status = "ok" });
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("ready")
});
app.Run();

public partial class Program;
