namespace RateLimiter.Api;

public sealed class RateLimitFilter(ApiKeyStore keys, ILogger<RateLimitFilter> logger) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var values = context.HttpContext.Request.Headers["X-Api-Key"];
        var key = values.Count == 1 ? values[0] : null;

        if (key is null || !keys.TryGetLimit(key, out _))
        {
            Log(StatusCodes.Status401Unauthorized, "unknown");
            return Results.Json(new { error = "Missing or unknown API key" }, statusCode: StatusCodes.Status401Unauthorized);
        }

        Log(StatusCodes.Status200OK, key);
        return await next(context);
    }

    // Only seeded keys reach the log, never other text sent by a client.
    private void Log(int status, string key) => logger.LogInformation("{Status} {ApiKey}", status, key);
}
