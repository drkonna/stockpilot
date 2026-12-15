using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StockPilot.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddLowStockAlertNotifiedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "NotifiedAt",
                table: "LowStockAlerts",
                type: "timestamp with time zone",
                nullable: true);

            // Backfill: alerts that are already open count as "already notified".
            // Without this, the first scan after the deploy would email every old alert at once.
            migrationBuilder.Sql(
                "UPDATE \"LowStockAlerts\" SET \"NotifiedAt\" = now() WHERE \"ResolvedAt\" IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NotifiedAt",
                table: "LowStockAlerts");
        }
    }
}
