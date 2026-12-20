using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClinicFlow.Server.Migrations
{
    /// <inheritdoc />
    public partial class AddQueueCheckInAndOutboxIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_ProcessedAtUtc",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_Appointments_PatientId",
                table: "Appointments");

            migrationBuilder.RenameIndex(
                name: "IX_Appointments_DoctorId_StartAtUtc",
                table: "Appointments",
                newName: "IX_Appointments_DoctorId_StartAtUtc_All");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_Pending_OccurredAtUtc",
                table: "OutboxMessages",
                column: "OccurredAtUtc",
                filter: "\"ProcessedAtUtc\" IS NULL AND \"RetryCount\" < 5");

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_CheckInToken",
                table: "Appointments",
                column: "CheckInToken",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_PatientId_StartAtUtc",
                table: "Appointments",
                columns: new[] { "PatientId", "StartAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_Pending_OccurredAtUtc",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_Appointments_CheckInToken",
                table: "Appointments");

            migrationBuilder.DropIndex(
                name: "IX_Appointments_PatientId_StartAtUtc",
                table: "Appointments");

            migrationBuilder.RenameIndex(
                name: "IX_Appointments_DoctorId_StartAtUtc_All",
                table: "Appointments",
                newName: "IX_Appointments_DoctorId_StartAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_ProcessedAtUtc",
                table: "OutboxMessages",
                column: "ProcessedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_PatientId",
                table: "Appointments",
                column: "PatientId");
        }
    }
}
