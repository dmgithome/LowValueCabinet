using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LowValueCabinet.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAutoApplyTriggerAndQuantityMode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Goods.SellPkgUnitNum: double? (REAL) → int? (INTEGER)
            // SQLite 不支持 ALTER COLUMN，需要通过临时表重建
            // 但 EF Core SQLite provider 会自动处理，这里用 AlterColumn
            migrationBuilder.AlterColumn<int>(
                name: "SellPkgUnitNum",
                table: "Goods",
                type: "INTEGER",
                nullable: true,
                oldClrType: typeof(double),
                oldType: "REAL",
                oldNullable: true);

            // 2. MonitoringStrategies: 新增 QuantityMode 列
            migrationBuilder.AddColumn<int>(
                name: "QuantityMode",
                table: "MonitoringStrategies",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            // 3. SetAutoApplications: 新增 TriggerMode 列
            migrationBuilder.AddColumn<int>(
                name: "TriggerMode",
                table: "SetAutoApplications",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TriggerMode",
                table: "SetAutoApplications");

            migrationBuilder.DropColumn(
                name: "QuantityMode",
                table: "MonitoringStrategies");

            migrationBuilder.AlterColumn<double>(
                name: "SellPkgUnitNum",
                table: "Goods",
                type: "REAL",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "INTEGER",
                oldNullable: true);
        }
    }
}
