using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LowValueCabinet.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMqttSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MqttSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    LocalEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    LocalPort = table.Column<int>(type: "INTEGER", nullable: false),
                    LocalUsername = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    LocalPassword = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    CentralEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    CentralHost = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    CentralPort = table.Column<int>(type: "INTEGER", nullable: false),
                    CentralUsername = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    CentralPassword = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    LocalHostIp = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    LocalHostName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    RegisterApiUrl = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    SyncApiUrl = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    ApiKey = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    SyncIntervalSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                    ReconnectIntervalSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MqttSettings", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MqttSettings");
        }
    }
}
