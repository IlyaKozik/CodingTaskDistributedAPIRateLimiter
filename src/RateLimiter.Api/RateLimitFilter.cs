namespace RateLimiter.Api;

public sealed class RateLimitFilter(
    ApiKeyStore keys, SlidingWindowLimiter limiter, ILogger<RateLimitFilter> logger) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var values = context.HttpContext.Request.Headers["X-Api-Key"];
        var key = values.Count == 1 ? values[0] : null;

        if (key is null || !keys.TryGetLimit(key, out var limit))
        {
            Log(StatusCodes.Status401Unauthorized, "unknown");
            return Results.Json(new { error = "Missing or unknown API key" }, statusCode: StatusCodes.Status401Unauthorized);
        }

        var remaining = await limiter.TryAdmitAsync(key, limit);

        var headers = context.HttpContext.Response.Headers;
        headers["X-RateLimit-Limit"] = limit.ToString();
        headers["X-RateLimit-Remaining"] = (remaining ?? 0).ToString();

        if (remaining is null)
        {
            // Whole seconds only, and the oldest counted request is less than 1 s old.
            headers.RetryAfter = "1";
            Log(StatusCodes.Status429TooManyRequests, key);
            return Results.Json(new { error = "Rate limit exceeded" }, statusCode: StatusCodes.Status429TooManyRequests);
        }

        Log(StatusCodes.Status200OK, key);
        return await next(context);
    }

    // Only seeded keys reach the log, never other text sent by a client.
    private void Log(int status, string key) => logger.LogInformation("{Status} {ApiKey}", status, key);
}
