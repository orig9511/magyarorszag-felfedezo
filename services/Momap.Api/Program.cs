using Momap.Api.Configuration;
using Momap.Api.Endpoints;
using Momap.Api.Middleware;
using Momap.Api.Security;
using Momap.Infrastructure;
using Momap.Infrastructure.Persistence.Entities;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using System.Threading.RateLimiting;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Json;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((_, _, configuration) => configuration
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console(new JsonFormatter()));

builder.Services
    .AddOptions<MomapOptions>()
    .BindConfiguration(MomapOptions.SectionName)
    .Configure(options =>
    {
        var configuredOrigins = builder.Configuration["MOMAP_ALLOWED_ORIGINS"];
        if (configuredOrigins is not null)
        {
            options.AllowedOrigins = configuredOrigins
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }
    })
    .Validate(options => options.AllowedOrigins.Length > 0 &&
        options.AllowedOrigins.All(MomapOptions.IsValidOrigin),
        "Momap:AllowedOrigins must contain one or more absolute HTTP(S) origins.")
    .ValidateOnStart();

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
        context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddScoped<AdminCookieEvents>();
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = IdentityConstants.ApplicationScheme;
        options.DefaultChallengeScheme = IdentityConstants.ApplicationScheme;
        options.DefaultSignInScheme = IdentityConstants.ApplicationScheme;
    })
    .AddCookie(IdentityConstants.ApplicationScheme, options =>
    {
        options.Cookie.Name = "__Host-Momap-Admin";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.EventsType = typeof(AdminCookieEvents);
    })
    .AddCookie(IdentityConstants.TwoFactorUserIdScheme, options =>
    {
        options.Cookie.Name = "__Host-Momap-2FA";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddCookie(IdentityConstants.ExternalScheme);

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("MomapAdminMfa", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireRole("system_admin");
        policy.AddRequirements(new MomapMfaRequirement());
    });
    options.AddPolicy("MomapOrganizationAdmin", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.AddRequirements(new OrganizationAdminRequirement());
    });
});
builder.Services.AddScoped<IAuthorizationHandler, MomapMfaHandler>();
builder.Services.AddScoped<IAuthorizationHandler, OrganizationAdminHandler>();

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-Momap-CSRF";
    options.Cookie.Name = "__Host-Momap-CSRF";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("admin-auth", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(10),
                QueueLimit = 0
            }));
});

var dataProtectionPath = builder.Configuration["MOMAP_DATA_PROTECTION_PATH"];
var dataProtection = builder.Services.AddDataProtection()
    .SetApplicationName("momap-admin");
if (!string.IsNullOrWhiteSpace(dataProtectionPath))
{
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(dataProtectionPath));
}

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapGet("/health/live", () => Results.Ok(new { status = "live" }))
    .WithName("Liveness")
    .WithTags("Health");
app.MapGet("/health/ready", () => Results.Ok(new { status = "ready" }))
    .WithName("Readiness")
    .WithTags("Health");

app.MapPublicApiEndpoints();
app.MapAdminAuthEndpoints();
app.MapAdminOperationsEndpoints();

app.Run();

public partial class Program;
