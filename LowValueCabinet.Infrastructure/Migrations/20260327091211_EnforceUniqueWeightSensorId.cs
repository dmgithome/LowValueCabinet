using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LowValueCabinet.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EnforceUniqueWeightSensorId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Weights_SensorId",
                table: "Weights");

            migrationBuilder.AlterColumn<string>(
                name: "SensorId",
                table: "Weights",
                type: "TEXT",
                maxLength: 100,
                nullable: true,
                collation: "NOCASE",
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Weights_SensorId",
                table: "Weights",
                column: "SensorId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Weights_SensorId",
                table: "Weights");

            migrationBuilder.AlterColumn<string>(
                name: "SensorId",
                table: "Weights",
                type: "TEXT",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldMaxLength: 100,
                oldNullable: true,
                oldCollation: "NOCASE");

            migrationBuilder.CreateIndex(
                name: "IX_Weights_SensorId",
                table: "Weights",
                column: "SensorId");
        }
    }
}
