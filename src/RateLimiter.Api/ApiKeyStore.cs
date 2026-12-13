namespace RateLimiter.Api;

public sealed class ApiKeyStore
{
    private readonly Dictionary<string, int> _limits;

    public ApiKeyStore(IConfiguration configuration)
    {
        var plans = configuration.GetRequiredSection("Plans").Get<Dictionary<string, int>>()!;
        _limits = configuration.GetRequiredSection("ApiKeys").Get<ApiKey[]>()!
            .ToDictionary(apiKey => apiKey.Key, apiKey => plans[apiKey.Plan], StringComparer.Ordinal);
    }

    public bool TryGetLimit(string key, out int limit) => _limits.TryGetValue(key, out limit);

    private sealed record ApiKey(string Key, string Plan);
}
