using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NewWorld.Api.Data;

namespace NewWorld.Api.Security;
public static class SecuritySetup
{
    public const string Inspector = "Inspector";
    public const string Supervisor = "Supervisor";
    public const string Members = "InspectionMembers";
    public static void AddSessionSecurity(this WebApplicationBuilder builder)
    {
        var demo = builder.Environment.IsEnvironment("Demo");
        builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(
            builder.Configuration.GetConnectionString("Postgres") ?? "Host=127.0.0.1;Database=not_configured"));
        builder.Services.AddIdentityCore<AppUser>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Password.RequiredLength = 12;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.Lockout.AllowedForNewUsers = true;
        }).AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<AppDbContext>().AddSignInManager();
        builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddCookie(IdentityConstants.ApplicationScheme, options =>
        {
            options.Cookie.Name = "newworld.session";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = demo ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
            options.SlidingExpiration = false;
            options.Events = new CookieAuthenticationEvents
            {
                OnValidatePrincipal = SecurityStampValidator.ValidatePrincipalAsync,
                OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; },
                OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; }
            };
        });
        builder.Services.AddAuthorization(options =>
        {
            options.AddPolicy(Members, policy => policy.RequireAuthenticatedUser().RequireRole(Inspector, Supervisor));
            options.AddPolicy(Inspector, policy => policy.RequireAuthenticatedUser().RequireRole(Inspector));
            options.AddPolicy(Supervisor, policy => policy.RequireRole(Supervisor));
        });
        builder.Services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
            options.Cookie.Name = "newworld.csrf";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = demo ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        });
        if (demo) builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
    }
}
