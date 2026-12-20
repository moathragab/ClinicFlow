using ClinicFlow.Server.Common.Data;
using Microsoft.Extensions.Caching.Distributed;

namespace ClinicFlow.Server.Common.Api;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/health/live", () => Results.Ok(new
        {
            status = "Healthy",
            timestampUtc = DateTimeOffset.UtcNow
        })).WithTags("Health");

        app.MapGet("/api/health", async (
            AppDbContext db,
            IDistributedCache cache,
            IConfiguration configuration,
            IHostEnvironment env,
            ILoggerFactory loggerFactory,
            CancellationToken ct) =>
        {
            var logger = loggerFactory.CreateLogger("ClinicFlow.Health");
            var dbOk = false;
            string? dbError = null;
            try
            {
                dbOk = await db.Database.CanConnectAsync(ct);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Health check database probe failed.");
                if (env.IsDevelopment()) dbError = ex.Message;
            }

            var redisConfigured = !string.IsNullOrWhiteSpace(configuration.GetConnectionString("Redis")) ||
                                  !string.IsNullOrWhiteSpace(configuration["REDIS_URL"]);
            var redisOk = !redisConfigured;
            string? redisError = null;
            if (redisConfigured)
            {
                try
                {
                    await cache.SetStringAsync("clinicflow:health:ping", "ok", new DistributedCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(10)
                    }, ct);
                    redisOk = await cache.GetStringAsync("clinicflow:health:ping", ct) == "ok";
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Health check Redis probe failed.");
                    if (env.IsDevelopment()) redisError = ex.Message;
                }
            }

            var healthy = dbOk && redisOk;
            var payload = new
            {
                status = healthy ? "Healthy" : "Degraded",
                database = dbOk ? "Healthy" : "Unhealthy",
                redis = !redisConfigured ? "Disabled (InMemory)" : (redisOk ? "Healthy" : "Unhealthy"),
                dbError,
                redisError,
                timestampUtc = DateTimeOffset.UtcNow
            };

            return healthy
                ? Results.Ok(payload)
                : Results.Json(payload, statusCode: StatusCodes.Status503ServiceUnavailable);
        }).WithTags("Health");

        return app;
    }
}
