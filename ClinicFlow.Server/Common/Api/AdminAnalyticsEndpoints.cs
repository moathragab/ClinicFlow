using ClinicFlow.Server.Common.Data;
using Dapper;

namespace ClinicFlow.Server.Common.Api;

public static class AdminAnalyticsEndpoints
{
    private sealed record SummaryRow(
        int TotalBookings,
        int ActiveBookings,
        int CheckedInCount,
        int ActiveDoctors,
        int SpecialtiesCount,
        decimal EstimatedRevenue,
        int OutboxPending);

    private sealed record SpecialtyCountRow(string Specialty, int Count);

    public static IEndpointRouteBuilder MapAdminAnalyticsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/admin/analytics", async (IDbConnectionFactory dbFactory, CancellationToken ct) =>
        {
            using var conn = await dbFactory.OpenConnectionAsync(ct);

            const string sql = """
                SELECT
                    COUNT(*)::int AS "TotalBookings",
                    COUNT(*) FILTER (WHERE "Status" <> 'Cancelled')::int AS "ActiveBookings",
                    COUNT(*) FILTER (WHERE "Status" IN ('CheckedIn', 'Completed'))::int AS "CheckedInCount",
                    (SELECT COUNT(*)::int FROM "Doctors" WHERE "IsActive" = true) AS "ActiveDoctors",
                    (SELECT COUNT(*)::int FROM "Specialties") AS "SpecialtiesCount",
                    COALESCE((
                        SELECT SUM(d."ConsultationFee")
                        FROM "Appointments" a
                        INNER JOIN "Doctors" d ON d."Id" = a."DoctorId"
                        WHERE a."Status" <> 'Cancelled'
                    ), 0) AS "EstimatedRevenue",
                    (SELECT COUNT(*)::int FROM "OutboxMessages" WHERE "ProcessedAtUtc" IS NULL AND "RetryCount" < 5) AS "OutboxPending"
                FROM "Appointments";

                SELECT s."Name" AS "Specialty", COUNT(*)::int AS "Count"
                FROM "Appointments" a
                INNER JOIN "Doctors" d ON d."Id" = a."DoctorId"
                INNER JOIN "Specialties" s ON s."Id" = d."SpecialtyId"
                WHERE a."Status" <> 'Cancelled'
                GROUP BY s."Name"
                ORDER BY "Count" DESC;
                """;

            await using var grid = await conn.QueryMultipleAsync(sql);
            var summary = await grid.ReadFirstAsync<SummaryRow>();
            var bySpecialty = (await grid.ReadAsync<SpecialtyCountRow>()).ToList();

            return Results.Ok(new
            {
                totalBookings = summary.TotalBookings,
                activeBookings = summary.ActiveBookings,
                checkedInCount = summary.CheckedInCount,
                activeDoctors = summary.ActiveDoctors,
                specialtiesCount = summary.SpecialtiesCount,
                estimatedRevenue = summary.EstimatedRevenue,
                outboxPending = summary.OutboxPending,
                bySpecialty
            });
        })
        .WithTags("Admin")
        .RequireAuthorization("AdminOnly");

        return app;
    }
}
