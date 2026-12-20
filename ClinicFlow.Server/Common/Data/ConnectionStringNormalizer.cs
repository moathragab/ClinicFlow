using Npgsql;
using StackExchange.Redis;

namespace ClinicFlow.Server.Common.Data;

public static class ConnectionStringNormalizer
{
    public static string NormalizePostgres(IConfiguration configuration, int defaultMaxPoolSize = 20)
    {
        var raw = configuration.GetConnectionString("DefaultConnection")
            ?? configuration["DATABASE_URL"];

        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new InvalidOperationException("Database connection string is missing. Set ConnectionStrings:DefaultConnection or DATABASE_URL.");
        }

        NpgsqlConnectionStringBuilder builder;
        if (raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
            raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            builder = ParsePostgresUri(raw);
        }
        else
        {
            builder = new NpgsqlConnectionStringBuilder(raw);
        }

        if (builder.KeepAlive == 0) builder.KeepAlive = 30;
        if (builder.ConnectionIdleLifetime == 300) builder.ConnectionIdleLifetime = 60;
        if (!raw.Contains("Maximum Pool Size", StringComparison.OrdinalIgnoreCase) &&
            !raw.Contains("MaxPoolSize", StringComparison.OrdinalIgnoreCase))
        {
            builder.MaxPoolSize = defaultMaxPoolSize;
        }

        return builder.ConnectionString;
    }

    public static string CreateHangfireConnectionString(string appConnectionString, int maxPoolSize = 5)
    {
        var builder = new NpgsqlConnectionStringBuilder(appConnectionString)
        {
            MaxPoolSize = maxPoolSize
        };
        return builder.ConnectionString;
    }

    public static ConfigurationOptions? NormalizeRedis(IConfiguration configuration)
    {
        var raw = configuration.GetConnectionString("Redis")
            ?? configuration["REDIS_URL"];

        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        ConfigurationOptions options;
        if (raw.StartsWith("redis://", StringComparison.OrdinalIgnoreCase) ||
            raw.StartsWith("rediss://", StringComparison.OrdinalIgnoreCase))
        {
            var uri = new Uri(raw);
            var port = uri.Port > 0 ? uri.Port : 6379;
            options = new ConfigurationOptions
            {
                EndPoints = { { uri.Host, port } },
                Ssl = string.Equals(uri.Scheme, "rediss", StringComparison.OrdinalIgnoreCase)
            };

            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                var parts = uri.UserInfo.Split(':', 2);
                if (parts.Length == 2)
                {
                    var user = Uri.UnescapeDataString(parts[0]);
                    if (!string.IsNullOrEmpty(user) && !string.Equals(user, "default", StringComparison.OrdinalIgnoreCase))
                    {
                        options.User = user;
                    }
                    options.Password = Uri.UnescapeDataString(parts[1]);
                }
                else if (parts.Length == 1 && !string.IsNullOrEmpty(parts[0]))
                {
                    options.Password = Uri.UnescapeDataString(parts[0]);
                }
            }
        }
        else
        {
            options = ConfigurationOptions.Parse(raw);
        }

        options.AbortOnConnectFail = false;
        if (options.ConnectTimeout <= 0 || options.ConnectTimeout > 5000) options.ConnectTimeout = 3000;
        if (options.SyncTimeout <= 0 || options.SyncTimeout > 5000) options.SyncTimeout = 3000;

        // Avoid 2s Windows IPv6 ::1 -> IPv4 127.0.0.1 fallback delay on Docker port bindings
        for (var i = 0; i < options.EndPoints.Count; i++)
        {
            if (options.EndPoints[i] is System.Net.DnsEndPoint dns &&
                string.Equals(dns.Host, "localhost", StringComparison.OrdinalIgnoreCase))
            {
                options.EndPoints[i] = new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, dns.Port);
            }
        }
        return options;
    }

    private static NpgsqlConnectionStringBuilder ParsePostgresUri(string uriString)
    {
        var uri = new Uri(uriString);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/')
        };

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            var parts = uri.UserInfo.Split(':', 2);
            builder.Username = Uri.UnescapeDataString(parts[0]);
            if (parts.Length == 2)
            {
                builder.Password = Uri.UnescapeDataString(parts[1]);
            }
        }

        if (!string.IsNullOrEmpty(uri.Query))
        {
            foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = pair.Split('=', 2);
                var key = Uri.UnescapeDataString(kv[0]).ToLowerInvariant();
                var val = kv.Length == 2 ? Uri.UnescapeDataString(kv[1]) : string.Empty;

                if (key == "sslmode" && Enum.TryParse<SslMode>(val.Replace("-", ""), ignoreCase: true, out var sslMode))
                {
                    builder.SslMode = sslMode;
                }
                else if (key == "channel_binding" && Enum.TryParse<ChannelBinding>(val, ignoreCase: true, out var cb))
                {
                    builder.ChannelBinding = cb;
                }
            }
        }

        return builder;
    }
}
