using RateLimiter.Api;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(new ApiKeyStore(builder.Configuration));

var redis = ConfigurationOptions.Parse(builder.Configuration.GetConnectionString("Redis")!);
// All containers start together: an instance must also start before Redis is ready.
redis.AbortOnConnectFail = false;
// The 5 s default timeout would outlast HAProxy's 3 s timeout server, whose 504 lacks the AC8 headers.
redis.AsyncTimeout = 1500;
redis.ConnectTimeout = 300;
redis.ReconnectRetryPolicy = new LinearRetry(100);
redis.HeartbeatInterval = TimeSpan.FromMilliseconds(100);
redis.BacklogPolicy = BacklogPolicy.FailFast;
builder.Services.AddSingleton(new SlidingWindowLimiter(await ConnectionMultiplexer.ConnectAsync(redis)));

var app = builder.Build();

app.MapGet("/api/ping", () => new { message = "pong" })
    .AddEndpointFilter<RateLimitFilter>();

app.Run();
