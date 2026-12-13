using StackExchange.Redis;

namespace RateLimiter.Api;

public sealed class SlidingWindowLimiter(IConnectionMultiplexer redis)
{
    private static readonly string Script = ReadScript();

    /// <summary>Returns the remaining budget, or null when the key is over its limit. Throws when Redis cannot be reached.</summary>
    public async Task<int?> TryAdmitAsync(string key, int limit)
    {
        var remaining = (int)await redis.GetDatabase().ScriptEvaluateAsync(
            Script, [$"rl:key:{key}"], [limit, Guid.NewGuid().ToString("N")]);

        return remaining < 0 ? null : remaining;
    }

    private static string ReadScript()
    {
        using var stream = typeof(SlidingWindowLimiter).Assembly.GetManifestResourceStream("sliding-window.lua")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
