using System.IO.Compression;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using ClinicFlow.Server.Common.Api;
using ClinicFlow.Server.Common.Caching;
using ClinicFlow.Server.Common.Data;
using ClinicFlow.Server.Common.Exceptions;
using ClinicFlow.Server.Common.Security;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using ClinicFlow.Server.Modules.Appointments.Api;
using ClinicFlow.Server.Modules.Appointments.Services;
using ClinicFlow.Server.Modules.Directory.Api;
using ClinicFlow.Server.Modules.Identity.Api;
using ClinicFlow.Server.Modules.Identity.Domain;
using ClinicFlow.Server.Modules.Identity.Services;
using ClinicFlow.Server.Modules.MedicalRecords.Api;
using ClinicFlow.Server.Modules.MedicalRecords.Services;
using ClinicFlow.Server.Modules.Notifications.Api;
using ClinicFlow.Server.Modules.Notifications.Services;
using ClinicFlow.Server.Modules.Realtime;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

var configuredUrls = Environment.GetEnvironmentVariable("ASPNETCORE_URLS");
var envPort = Environment.GetEnvironmentVariable("PORT");
if (string.IsNullOrWhiteSpace(configuredUrls) && int.TryParse(envPort, out var portNumber) && portNumber is > 0 and <= 65535)
{
    builder.WebHost.UseUrls($"http://+:{portNumber}");
}

builder.Host.UseSerilog((ctx, cfg) =>
    cfg.ReadFrom.Configuration(ctx.Configuration)
       .Enrich.FromLogContext()
       .WriteTo.Console());

builder.Services.AddResponseCompression(opt =>
{
    opt.EnableForHttps = true;
    opt.Providers.Add<BrotliCompressionProvider>();
    opt.Providers.Add<GzipCompressionProvider>();
    opt.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(["image/svg+xml", "application/problem+json"]);
});
builder.Services.Configure<BrotliCompressionProviderOptions>(opt => opt.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(opt => opt.Level = CompressionLevel.Fastest);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddOpenApi();
builder.Services.Configure<ForwardedHeadersOptions>(opt =>
{
    opt.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    opt.KnownIPNetworks.Clear();
    opt.KnownProxies.Clear();
});

builder.Services.AddRateLimiter(opt =>
{
    opt.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    opt.OnRejected = async (ctx, ct) =>
    {
        if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            ctx.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
        }
        else
        {
            ctx.HttpContext.Response.Headers.RetryAfter = "60";
        }
        await ctx.HttpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = "Too many requests",
            Detail = "Rate limit exceeded. Please wait a moment and try again.",
            Instance = ctx.HttpContext.Request.Path
        }, ct);
    };
    opt.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
    {
        if (!ctx.Request.Path.StartsWithSegments("/api") || ctx.Request.Path.StartsWithSegments("/api/health"))
        {
            return RateLimitPartition.GetNoLimiter("static");
        }
        var key = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 180,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });
    opt.AddPolicy("auth", ctx =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
    opt.AddPolicy("booking", ctx =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
    opt.AddPolicy("uploads", ctx =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

var connectionString = ConnectionStringNormalizer.NormalizePostgres(builder.Configuration);

builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
builder.Services.AddDbContext<AppDbContext>((sp, opt) =>
    opt.UseNpgsql(sp.GetRequiredService<NpgsqlDataSource>(), npgsql =>
        npgsql.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(5),
            errorCodesToAdd: null)));
builder.Services.AddSingleton<IDbConnectionFactory, NpgsqlConnectionFactory>();
Dapper.SqlMapper.AddTypeHandler(new DateTimeOffsetHandler());

var redisOptions = ConnectionStringNormalizer.NormalizeRedis(builder.Configuration);
if (redisOptions is not null)
{
    builder.Services.AddStackExchangeRedisCache(opt => opt.ConfigurationOptions = redisOptions);
}
else
{
    builder.Services.AddDistributedMemoryCache();
}

builder.Services.AddSingleton<RedisCacheHelper>();
builder.Services.AddSignalR();
builder.Services.AddSingleton<IClinicRealtimeNotifier, ClinicRealtimeNotifier>();
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<SlotEngine>();
builder.Services.AddScoped<IFileStorageService, CloudinaryFileStorageService>();
builder.Services.AddScoped<OutboxProcessorJob>();
builder.Services.AddScoped<MaintenanceCleanupJob>();

var hangfireEnabled = !builder.Environment.IsEnvironment("Testing") &&
                      builder.Configuration.GetValue("Hangfire:Enabled", true);
if (hangfireEnabled)
{
    var hangfireConnectionString = ConnectionStringNormalizer.CreateHangfireConnectionString(connectionString, maxPoolSize: 5);
    builder.Services.AddHangfire(cfg => cfg
        .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
        .UseSimpleAssemblyNameTypeSerializer()
        .UseRecommendedSerializerSettings()
        .UsePostgreSqlStorage(
            opt => opt.UseNpgsqlConnection(hangfireConnectionString),
            new PostgreSqlStorageOptions
            {
                QueuePollInterval = TimeSpan.FromSeconds(30),
                InvisibilityTimeout = TimeSpan.FromMinutes(5),
                DistributedLockTimeout = TimeSpan.FromMinutes(2),
            }));
    builder.Services.AddHangfireServer(opt =>
    {
        opt.WorkerCount = builder.Environment.IsDevelopment() ? 1 : 2;
        opt.SchedulePollingInterval = TimeSpan.FromSeconds(30);
    });
}

var jwtKey = builder.Configuration["Jwt:SigningKey"]
    ?? throw new InvalidOperationException("Jwt:SigningKey is missing.");
if (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing") &&
    (jwtKey.Length < 32 || jwtKey.Contains("Dev_Signing_Key", StringComparison.OrdinalIgnoreCase)))
{
    throw new InvalidOperationException("Production Jwt:SigningKey must be a strong secret of at least 32 characters.");
}
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "ClinicFlow";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "ClinicFlow.Clients";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        opt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
        opt.Events = new JwtBearerEvents
        {
            OnMessageReceived = ctx =>
            {
                if (string.IsNullOrEmpty(ctx.Token) &&
                    ctx.HttpContext.Request.Path.StartsWithSegments("/hubs") &&
                    ctx.Request.Query.TryGetValue("access_token", out var accessToken) &&
                    !string.IsNullOrWhiteSpace(accessToken))
                {
                    ctx.Token = accessToken;
                }
                if (string.IsNullOrEmpty(ctx.Token) &&
                    ctx.Request.Cookies.TryGetValue(TokenService.AccessCookieName, out var cookieToken))
                {
                    ctx.Token = cookieToken;
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("AdminOnly", p => p.RequireRole(ClinicRoles.Admin))
    .AddPolicy("DoctorOnly", p => p.RequireRole(ClinicRoles.Doctor))
    .AddPolicy("PatientOnly", p => p.RequireRole(ClinicRoles.Patient))
    .AddPolicy("DoctorOrAdmin", p => p.RequireRole(ClinicRoles.Doctor, ClinicRoles.Admin));

var rawCorsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
var singleCorsOrigins = builder.Configuration["Cors:AllowedOrigins"];
if (rawCorsOrigins.Length == 0 && !string.IsNullOrWhiteSpace(singleCorsOrigins))
{
    rawCorsOrigins = singleCorsOrigins.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
var allowedOrigins = rawCorsOrigins
    .Where(o => !string.IsNullOrWhiteSpace(o))
    .Select(o => o.Trim().TrimEnd('/'))
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();

builder.Services.AddCors(opt =>
{
    opt.AddDefaultPolicy(policy =>
    {
        if (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing"))
        {
            policy.SetIsOriginAllowed(_ => true)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        }
        else if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        }
    });
});

var app = builder.Build();

app.UseForwardedHeaders();
app.UseCors();
app.Use(async (ctx, next) =>
{
    ctx.Response.OnStarting(() =>
    {
        ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
        ctx.Response.Headers["X-Frame-Options"] = "DENY";
        ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        ctx.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        ctx.Response.Headers["Content-Security-Policy"] =
            "default-src 'self'; " +
            "script-src 'self' https://accounts.google.com; " +
            "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com https://accounts.google.com; " +
            "font-src 'self' https://fonts.gstatic.com data:; " +
            "img-src 'self' https://res.cloudinary.com https://*.googleusercontent.com data: blob:; " +
            "frame-src https://accounts.google.com; " +
            "connect-src 'self' ws: wss: https://accounts.google.com https://oauth2.googleapis.com; " +
            "object-src 'none'; base-uri 'self'; frame-ancestors 'none'";
        return Task.CompletedTask;
    });
    await next();
});
app.UseExceptionHandler();
app.UseResponseCompression();
app.UseSerilogRequestLogging();
System.IO.Directory.CreateDirectory(Path.Combine(app.Environment.ContentRootPath, "wwwroot"));
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        var path = ctx.Context.Request.Path.Value ?? string.Empty;
        if (path.EndsWith("/index.html", StringComparison.OrdinalIgnoreCase) || path.Equals("/index.html", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
        }
        else if (path.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers["Cache-Control"] = "public, max-age=86400";
        }
        else if (path.EndsWith(".js", StringComparison.OrdinalIgnoreCase) ||
                 path.EndsWith(".css", StringComparison.OrdinalIgnoreCase) ||
                 path.EndsWith(".woff2", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers["Cache-Control"] = "public, max-age=31536000, immutable";
        }
    }
});
app.MapStaticAssets();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
{
    app.UseHsts();
    if (app.Configuration.GetValue("HttpsRedirection:Enabled", false))
    {
        app.UseHttpsRedirection();
    }
}
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapAuthEndpoints();
app.MapDirectoryEndpoints();
app.MapAppointmentEndpoints();
app.MapMedicalRecordEndpoints();
app.MapNotificationEndpoints();
app.MapAdminAnalyticsEndpoints();
app.MapHub<ClinicHub>("/hubs/clinic");
app.MapFallbackToFile("/index.html");

var enableDemoData = app.Configuration.GetValue("Seed:EnableDemoData", true);
DoctorPortalAccess.AllowSharedDemoPortal = app.Configuration.GetValue("Auth:EnableSharedDemoDoctorPortal", enableDemoData);

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
    await db.Database.MigrateAsync();
    if (enableDemoData)
    {
        await SeedData.EnsureSeededAsync(db, hasher);
    }
}

if (hangfireEnabled)
{
    var recurringJobs = app.Services.GetRequiredService<IRecurringJobManager>();
    recurringJobs.AddOrUpdate<OutboxProcessorJob>(
        "process-outbox-notifications",
        job => job.ProcessPendingAsync(CancellationToken.None),
        Cron.Minutely);
    recurringJobs.AddOrUpdate<MaintenanceCleanupJob>(
        "purge-expired-tokens-and-outbox",
        job => job.PurgeExpiredRecordsAsync(CancellationToken.None),
        Cron.Daily);
}

app.Run();

public partial class Program;
