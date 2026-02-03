using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LowValueCabinet.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDeviceDiscoveryFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DeviceType",
                table: "SendedMacAndIps",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "FirmwareVersion",
                table: "SendedMacAndIps",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "SendedMacAndIps",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FirmwareVersion",
                table: "NeighborSensors",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "NeighborSensors",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubCode",
                table: "NeighborSensors",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeviceType",
                table: "SendedMacAndIps");

            migrationBuilder.DropColumn(
                name: "FirmwareVersion",
                table: "SendedMacAndIps");

            migrationBuilder.DropColumn(
                name: "Name",
                table: "SendedMacAndIps");

            migrationBuilder.DropColumn(
                name: "FirmwareVersion",
                table: "NeighborSensors");

            migrationBuilder.DropColumn(
                name: "Name",
                table: "NeighborSensors");

            migrationBuilder.DropColumn(
                name: "SubCode",
                table: "NeighborSensors");
        }
    }
}
