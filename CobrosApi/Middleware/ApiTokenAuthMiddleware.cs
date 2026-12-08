using System.Security.Claims;

namespace CobrosApi.Middleware;

public class ApiTokenAuthMiddleware
{
    private readonly RequestDelegate _next;
    private readonly string _expectedToken;

    public ApiTokenAuthMiddleware(RequestDelegate next, IConfiguration configuration)
    {
        _next = next;
        _expectedToken = configuration["Security:ApiToken"]
            ?? throw new InvalidOperationException("Security:ApiToken no está configurado.");
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? string.Empty;

        // Permitir acceso libre a Swagger y Healthcheck
        if (path.StartsWith("/swagger", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/health", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        string? providedToken = null;

        if (context.Request.Headers.TryGetValue("Authorization", out var authHeader))
        {
            var headerValue = authHeader.ToString();
            if (headerValue.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                providedToken = headerValue["Bearer ".Length..].Trim();
            }
        }
        else if (context.Request.Headers.TryGetValue("X-Api-Key", out var apiKeyHeader))
        {
            providedToken = apiKeyHeader.ToString().Trim();
        }

        if (string.IsNullOrEmpty(providedToken) || providedToken != _expectedToken)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(new
            {
                type = "https://httpstatuses.com/401",
                title = "No autorizado",
                status = 401,
                detail = "Token ausente o inválido. Envíe el header 'Authorization: Bearer <token>' o 'X-Api-Key: <token>'."
            });
            return;
        }

        var usuarioSistema = context.Request.Headers.TryGetValue("X-User", out var userHeader) &&
                             !string.IsNullOrWhiteSpace(userHeader)
            ? userHeader.ToString().Trim()
            : "sistema-api";

        var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, usuarioSistema) }, "ApiToken");
        context.User = new ClaimsPrincipal(identity);

        await _next(context);
    }
}