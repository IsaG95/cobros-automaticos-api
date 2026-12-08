using System.Diagnostics;

namespace CobrosApi.Middleware;

public class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var stopwatch = Stopwatch.StartNew();
        var method = context.Request.Method;
        var path = context.Request.Path;

        await _next(context);

        stopwatch.Stop();
        var statusCode = context.Response.StatusCode;
        var user = context.User?.Identity?.Name ?? "anonimo";

        _logger.LogInformation(
            "HTTP {Method} {Path} respondió {StatusCode} en {ElapsedMs} ms | Usuario: {User}",
            method, path, statusCode, stopwatch.ElapsedMilliseconds, user);
    }
}