using System.Data;
using Npgsql;

namespace ClinicFlow.Server.Common.Data;

public interface IDbConnectionFactory
{
    Task<IDbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default);
}

public sealed class NpgsqlConnectionFactory(NpgsqlDataSource dataSource, ILogger<NpgsqlConnectionFactory> logger)
    : IDbConnectionFactory
{
    private const int MaxAttempts = 3;

    public async Task<IDbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await dataSource.OpenConnectionAsync(cancellationToken);
            }
            catch (Exception ex) when (attempt < MaxAttempts && IsTransientOpenFailure(ex))
            {
                logger.LogWarning(
                    ex,
                    "Transient PostgreSQL connection failure on attempt {Attempt}/{MaxAttempts}. Retrying...",
                    attempt,
                    MaxAttempts);
                await Task.Delay(TimeSpan.FromMilliseconds(200 * attempt), cancellationToken);
            }
        }
    }

    private static bool IsTransientOpenFailure(Exception ex) =>
        ex is NpgsqlException or IOException or TimeoutException;
}
