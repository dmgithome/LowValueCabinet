using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LowValueCabinet.Infrastructure.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20260209170000_RefactorStrategyConfigV2")]
    /// <inheritdoc />
    public partial class RefactorStrategyConfigV2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "GlobalWarningEnabled",
                table: "SetAutoApplications",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "BlockRetriggerUntilReplenished",
                table: "SetAutoApplications",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "FixedApplyQuantity",
                table: "MonitoringStrategies",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TargetStockQuantity",
                table: "MonitoringStrategies",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GlobalWarningEnabled",
                table: "SetAutoApplications");

            migrationBuilder.DropColumn(
                name: "BlockRetriggerUntilReplenished",
                table: "SetAutoApplications");

            migrationBuilder.DropColumn(
                name: "FixedApplyQuantity",
                table: "MonitoringStrategies");

            migrationBuilder.DropColumn(
                name: "TargetStockQuantity",
                table: "MonitoringStrategies");
        }
    }
}
