using Momap.Api.Configuration;
using Momap.Api.Endpoints;
using Momap.Api.Middleware;
using Momap.Infrastructure;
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

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();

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

app.Run();

public partial class Program;
