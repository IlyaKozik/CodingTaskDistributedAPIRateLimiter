using RateLimiter.Api;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(new ApiKeyStore(builder.Configuration));

var redis = ConfigurationOptions.Parse(builder.Configuration.GetConnectionString("Redis")!);
// All containers start together: an instance must also start before Redis is ready.
redis.AbortOnConnectFail = false;
builder.Services.AddSingleton(new SlidingWindowLimiter(await ConnectionMultiplexer.ConnectAsync(redis)));

var app = builder.Build();

app.MapGet("/api/ping", () => new { message = "pong" })
    .AddEndpointFilter<RateLimitFilter>();

app.Run();
