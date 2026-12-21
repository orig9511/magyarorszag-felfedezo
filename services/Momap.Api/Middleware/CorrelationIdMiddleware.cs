using Serilog.Context;

namespace Momap.Api.Middleware;

public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-ID";
    private const int MaxLength = 64;

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = Normalize(context.Request.Headers[HeaderName].FirstOrDefault());
        context.Response.OnStarting(static state =>
        {
            var (response, id) = ((HttpResponse Response, string Id))state!;
            response.Headers[HeaderName] = id;
            return Task.CompletedTask;
        }, (context.Response, correlationId));

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }

    private static string Normalize(string? value) =>
        !string.IsNullOrEmpty(value) &&
        value.Length <= MaxLength &&
        value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.')
            ? value
            : Guid.NewGuid().ToString("N");
}
