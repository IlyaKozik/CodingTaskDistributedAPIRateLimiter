using RateLimiter.Api;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(new ApiKeyStore(builder.Configuration));

var app = builder.Build();

app.MapGet("/api/ping", () => new { message = "pong" })
    .AddEndpointFilter<RateLimitFilter>();

app.Run();
