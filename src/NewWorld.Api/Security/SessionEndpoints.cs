using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using NewWorld.Api.Data;
namespace NewWorld.Api.Security;
public static class SessionEndpoints
{
    public static void MapSession(this WebApplication app)
    {
        var session = app.MapGroup("/api/session");
        session.MapGet("/csrf", (HttpContext context, IAntiforgery csrf) => Results.Ok(new { requestToken = csrf.GetAndStoreTokens(context).RequestToken }));
        session.MapPost("/login", async (Login request, HttpContext context, IAntiforgery csrf,
            SignInManager<AppUser> signIn, IHostEnvironment environment) =>
        {
            if (!await ValidCsrf(context, csrf)) return CsrfError();
            var errors = new Dictionary<string, string[]>();
            if (string.IsNullOrWhiteSpace(request.Email) || !new EmailAddressAttribute().IsValid(request.Email)) errors["email"] = ["Ingresá un correo válido."];
            if (string.IsNullOrEmpty(request.Password)) errors["password"] = ["Ingresá la contraseña."];
            if (errors.Count > 0) return Results.ValidationProblem(errors);
            var email = request.Email!.Trim();
            if (!environment.IsEnvironment("Demo") && DemoAccounts.IsReserved(email)) return InvalidCredentials();
            var result = await signIn.PasswordSignInAsync(email, request.Password!, false, lockoutOnFailure: true);
            return result.Succeeded ? Results.NoContent() : InvalidCredentials();
        });
        session.MapGet("/me", (ClaimsPrincipal user) => Results.Ok(new
        {
            id = user.FindFirstValue(ClaimTypes.NameIdentifier), email = user.FindFirstValue(ClaimTypes.Email),
            roles = user.FindAll(ClaimTypes.Role).Select(x => x.Value).ToArray()
        })).RequireAuthorization(SecuritySetup.Members);
        session.MapPost("/logout", async (HttpContext context, IAntiforgery csrf, SignInManager<AppUser> signIn) =>
        {
            if (!await ValidCsrf(context, csrf)) return CsrfError();
            await signIn.SignOutAsync(); return Results.NoContent();
        }).RequireAuthorization(SecuritySetup.Members);
        // Read-only authorization probe; no inspection or decision flow exists in this stage.
        session.MapGet("/supervisor-check", () => Results.Ok(new { allowed = true })).RequireAuthorization(SecuritySetup.Supervisor);
    }
    private static IResult InvalidCredentials() => Results.Problem(statusCode: 401, title: "Credenciales no válidas.");
    private static IResult CsrfError() => Results.ValidationProblem(new Dictionary<string, string[]> { ["csrf"] = ["Actualizá el token de la sesión e intentá otra vez."] });
    private static async Task<bool> ValidCsrf(HttpContext context, IAntiforgery csrf)
    {
        try { await csrf.ValidateRequestAsync(context); return true; }
        catch (AntiforgeryValidationException) { return false; }
    }
}
public sealed record Login(string? Email, string? Password);
