using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClinicFlow.Server.Common.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPerformanceIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Appointments_StartAtUtc",
                table: "Appointments",
                column: "StartAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Appointments_StartAtUtc",
                table: "Appointments");
        }
    }
}
