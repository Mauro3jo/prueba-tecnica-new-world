using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NewWorld.Api.Data;
namespace NewWorld.Api.Security;
public static class DemoAccounts
{
    public const string InspectorEmail = "inspector@demo.invalid";
    public const string SupervisorEmail = "supervisor@demo.invalid";
    public static bool IsReserved(string email) => email.Equals(InspectorEmail, StringComparison.OrdinalIgnoreCase)
        || email.Equals(SupervisorEmail, StringComparison.OrdinalIgnoreCase);
    public static async Task InitializeAsync(WebApplication app)
    {
        var migrate = app.Configuration.GetValue<bool>("Database:ApplyMigrations");
        var seed = app.Configuration.GetValue<bool>("Demo:SeedUsers");
        var inspections = app.Configuration.GetValue<bool>("Demo:SeedInspections");
        if ((migrate || seed || inspections) && !app.Environment.IsEnvironment("Demo"))
            throw new InvalidOperationException("Automatic migrations and demo users require the Demo environment.");
        if (inspections && !seed) throw new InvalidOperationException("Inspection examples require Demo:SeedUsers for reserved demo accounts.");
        if (!migrate && !seed && !inspections) return;
        if (string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("Postgres")))
            throw new InvalidOperationException("Configure PostgreSQL explicitly before demo initialization.");
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (migrate) await db.Database.MigrateAsync();
        if (seed) await SeedAsync(scope.ServiceProvider);
        if (inspections) await DemoInspections.SeedAsync(scope.ServiceProvider);
    }
    public static async Task SeedAsync(IServiceProvider services)
    {
        if (!services.GetRequiredService<IHostEnvironment>().IsEnvironment("Demo"))
            throw new InvalidOperationException("Demo users require the Demo environment.");
        var configuration = services.GetRequiredService<IConfiguration>();
        var db = services.GetRequiredService<AppDbContext>();
        if (!File.Exists(configuration["Demo:CredentialsFile"]) && await db.Users.AnyAsync(x => x.Email == InspectorEmail || x.Email == SupervisorEmail))
            throw new InvalidOperationException("Demo credential file is missing for existing accounts; restore it or reset the disposable demo volumes together.");
        var credentials = await CredentialsAsync(configuration);
        var users = services.GetRequiredService<UserManager<AppUser>>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        foreach (var entry in credentials)
        {
            if (!await roles.RoleExistsAsync(entry.Role)) Require(await roles.CreateAsync(new IdentityRole<Guid>(entry.Role) { Id = Guid.NewGuid() }));
            var user = await users.FindByEmailAsync(entry.Email);
            if (user is null)
            {
                user = new AppUser { UserName = entry.Email, Email = entry.Email, EmailConfirmed = true, LockoutEnabled = true };
                Require(await users.CreateAsync(user, entry.Password));
            }
            if ((await users.GetRolesAsync(user)).Any(role => role != entry.Role))
                throw new InvalidOperationException("Conflicting demo roles; refusing to alter existing privileges.");
            if (!await users.IsInRoleAsync(user, entry.Role)) Require(await users.AddToRoleAsync(user, entry.Role));
        }
        await transaction.CommitAsync();
    }
    private static async Task<DemoCredential[]> CredentialsAsync(IConfiguration configuration)
    {
        var path = configuration["Demo:CredentialsFile"];
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
            throw new InvalidOperationException("Demo:CredentialsFile must be an explicit absolute local path.");
        if (File.Exists(path))
        {
            if (!OperatingSystem.IsWindows() && (File.GetUnixFileMode(path) &
                (UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute)) != 0)
                throw new InvalidOperationException("Demo credential file must be readable only by its owner.");
            var existing = JsonSerializer.Deserialize<DemoCredential[]>(await File.ReadAllTextAsync(path));
            if (existing is not { Length: 2 } || existing.Count(x => x.Email == InspectorEmail && x.Role == SecuritySetup.Inspector) != 1
                || existing.Count(x => x.Email == SupervisorEmail && x.Role == SecuritySetup.Supervisor) != 1
                || existing.Any(x => string.IsNullOrWhiteSpace(x.Password)))
                throw new InvalidOperationException("Invalid local demo credential file.");
            return existing;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var credentials = new[]
        {
            new DemoCredential(InspectorEmail, GeneratePassword(), SecuritySetup.Inspector),
            new DemoCredential(SupervisorEmail, GeneratePassword(), SecuritySetup.Supervisor)
        };
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        await using var file = new FileStream(path, options);
        await JsonSerializer.SerializeAsync(file, credentials, new JsonSerializerOptions { WriteIndented = true });
        return credentials;
    }
    private static string GeneratePassword() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)) + "aA1!";
    private static void Require(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException("Demo account setup failed: " + string.Join(",", result.Errors.Select(x => x.Code)));
    }
}

public sealed record DemoCredential(string Email, string Password, string Role);
