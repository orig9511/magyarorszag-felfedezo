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
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Momap.Infrastructure.Persistence;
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

var allowedOrigins = builder.Configuration["MOMAP_ALLOWED_ORIGINS"]?
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    ?? ["http://localhost:4200", "http://localhost:4201"];
builder.Services.AddCors(options =>
{
    options.AddPolicy("MomapPages", policy =>
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials());
});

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
        options.Cookie.SameSite = DeploymentConfiguration.ParseSameSite(builder.Configuration["MOMAP_AUTH_COOKIE_SAMESITE"]);
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.EventsType = typeof(AdminCookieEvents);
    })
    .AddCookie(IdentityConstants.TwoFactorUserIdScheme, options =>
    {
        options.Cookie.Name = "__Host-Momap-2FA";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = DeploymentConfiguration.ParseSameSite(builder.Configuration["MOMAP_AUTH_COOKIE_SAMESITE"]);
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddCookie(IdentityConstants.ExternalScheme, options =>
    {
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = DeploymentConfiguration.ParseSameSite(builder.Configuration["MOMAP_AUTH_COOKIE_SAMESITE"]);
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    });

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
    options.Cookie.SameSite = DeploymentConfiguration.ParseSameSite(builder.Configuration["MOMAP_AUTH_COOKIE_SAMESITE"]);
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

if (bool.TryParse(builder.Configuration["MOMAP_TRUST_FORWARDED_HEADERS"], out var trustForwarded) &&
    trustForwarded)
{
    var forwardedOptions = new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
    };
    forwardedOptions.KnownIPNetworks.Clear();
    forwardedOptions.KnownProxies.Clear();
    app.UseForwardedHeaders(forwardedOptions);
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors("MomapPages");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}
if (bool.TryParse(builder.Configuration["MOMAP_HTTPS_REDIRECTION"], out var httpsRedirect) &&
    httpsRedirect)
{
    app.UseHttpsRedirection();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapGet("/health/live", () => Results.Ok(new { status = "live" }))
    .WithName("Liveness")
    .WithTags("Health");
app.MapGet("/health/ready", async (
        IServiceScopeFactory scopeFactory,
        CancellationToken cancellationToken) =>
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MomapDbContext>();
        try
        {
            var connected = await db.Database.CanConnectAsync(cancellationToken);
            return connected
                ? Results.Ok(new { status = "ready" })
                : Results.Json(new { status = "not-ready" }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        catch (Exception)
        {
            return Results.Json(new { status = "not-ready" }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    })
    .AllowAnonymous()
    .WithName("Readiness")
    .WithTags("Health");

app.MapPublicApiEndpoints();
app.MapAdminAuthEndpoints();
app.MapAdminOperationsEndpoints();

app.Run();

public partial class Program;
