using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LowValueCabinet.CentralRouter.Migrations
{
    /// <inheritdoc />
    public partial class AddHeartbeatMonitoring : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CabinetRoutes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CabinetMac = table.Column<string>(type: "TEXT", nullable: false),
                    OwnerHostIp = table.Column<string>(type: "TEXT", nullable: false),
                    ActualHostIp = table.Column<string>(type: "TEXT", nullable: true),
                    Name = table.Column<string>(type: "TEXT", nullable: true),
                    OwnerOnline = table.Column<bool>(type: "INTEGER", nullable: true),
                    OwnerLastSeenAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastSeenAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    RegisteredAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CabinetRoutes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "HostRoutes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    HostIp = table.Column<string>(type: "TEXT", nullable: false),
                    HostName = table.Column<string>(type: "TEXT", nullable: true),
                    LastHeartbeatAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastRegisterAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    TotalCabinets = table.Column<int>(type: "INTEGER", nullable: false),
                    OnlineCabinets = table.Column<int>(type: "INTEGER", nullable: false),
                    TotalSensors = table.Column<int>(type: "INTEGER", nullable: false),
                    OnlineSensors = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HostRoutes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SensorRoutes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SensorId = table.Column<string>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: true),
                    OwnerHostIp = table.Column<string>(type: "TEXT", nullable: false),
                    ActualHostIp = table.Column<string>(type: "TEXT", nullable: true),
                    CabinetMac = table.Column<string>(type: "TEXT", nullable: true),
                    OwnerOnline = table.Column<bool>(type: "INTEGER", nullable: true),
                    OwnerLastSeenAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastSeenAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    RegisteredAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SensorRoutes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CabinetRoutes_ActualHostIp",
                table: "CabinetRoutes",
                column: "ActualHostIp");

            migrationBuilder.CreateIndex(
                name: "IX_CabinetRoutes_CabinetMac",
                table: "CabinetRoutes",
                column: "CabinetMac",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CabinetRoutes_OwnerHostIp",
                table: "CabinetRoutes",
                column: "OwnerHostIp");

            migrationBuilder.CreateIndex(
                name: "IX_HostRoutes_HostIp",
                table: "HostRoutes",
                column: "HostIp",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HostRoutes_LastHeartbeatAt",
                table: "HostRoutes",
                column: "LastHeartbeatAt");

            migrationBuilder.CreateIndex(
                name: "IX_SensorRoutes_ActualHostIp",
                table: "SensorRoutes",
                column: "ActualHostIp");

            migrationBuilder.CreateIndex(
                name: "IX_SensorRoutes_OwnerHostIp",
                table: "SensorRoutes",
                column: "OwnerHostIp");

            migrationBuilder.CreateIndex(
                name: "IX_SensorRoutes_SensorId",
                table: "SensorRoutes",
                column: "SensorId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CabinetRoutes");

            migrationBuilder.DropTable(
                name: "HostRoutes");

            migrationBuilder.DropTable(
                name: "SensorRoutes");
        }
    }
}
