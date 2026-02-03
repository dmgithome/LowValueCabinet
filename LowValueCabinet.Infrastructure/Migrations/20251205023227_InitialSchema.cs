using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LowValueCabinet.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ApplyOrderFails",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    CabinetGroupId = table.Column<int>(type: "INTEGER", nullable: false),
                    RepositoryId = table.Column<int>(type: "INTEGER", nullable: false),
                    ApplyType = table.Column<int>(type: "INTEGER", nullable: false),
                    Comment = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    FailReason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    RequestData = table.Column<string>(type: "TEXT", nullable: true),
                    ResponseData = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplyOrderFails", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ApplyOrders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    CabinetGroupId = table.Column<int>(type: "INTEGER", nullable: false),
                    RepositoryId = table.Column<int>(type: "INTEGER", nullable: false),
                    ApplyType = table.Column<int>(type: "INTEGER", nullable: false),
                    Comment = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    IsSubmittedToSpd = table.Column<bool>(type: "INTEGER", nullable: false),
                    SpdOrderId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    State = table.Column<int>(type: "INTEGER", nullable: false),
                    Finished = table.Column<bool>(type: "INTEGER", nullable: false),
                    FailReason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplyOrders", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CabinetGroups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    RpId = table.Column<int>(type: "INTEGER", nullable: false),
                    BindRepName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Location = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    DepName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    DepLocation = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                    UpdatedBy = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CabinetGroups", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Goods",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SubCode = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Spec = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Brand = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Unit = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    Supplier = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Manufacturer = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    SpmId = table.Column<long>(type: "INTEGER", nullable: true),
                    SpsId = table.Column<long>(type: "INTEGER", nullable: false),
                    MainCode = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    ProcPkgSpec = table.Column<string>(type: "TEXT", nullable: true),
                    ProcPkgUnitNum = table.Column<double>(type: "REAL", nullable: true),
                    ProcPkgUnit = table.Column<string>(type: "TEXT", nullable: true),
                    SellPkgSpec = table.Column<string>(type: "TEXT", nullable: true),
                    SellPkgUnitNum = table.Column<double>(type: "REAL", nullable: true),
                    SellPkgUnit = table.Column<string>(type: "TEXT", nullable: true),
                    HospId = table.Column<int>(type: "INTEGER", nullable: true),
                    UnitWeight = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: false),
                    IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                    UpdatedBy = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Goods", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GoodsUnitWeights",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SubCode = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    UnitWeight = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GoodsUnitWeights", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "IntegrationEndpoints",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Url = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IntegrationEndpoints", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MonitoringItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CabinetGroupId = table.Column<int>(type: "INTEGER", nullable: false),
                    SubCode = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    CurrentTotal = table.Column<int>(type: "INTEGER", nullable: false),
                    LifecycleState = table.Column<int>(type: "INTEGER", nullable: false),
                    Severity = table.Column<int>(type: "INTEGER", nullable: false),
                    IsInPool = table.Column<bool>(type: "INTEGER", nullable: false),
                    EnterPoolAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ExitPoolAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastStateChangedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    LastApplyAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastReplenishedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastApplyType = table.Column<byte>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MonitoringItems", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MonitoringStrategies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CabinetGroupId = table.Column<int>(type: "INTEGER", nullable: false),
                    SubCode = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    IsWarningEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsAutoApplyEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    WarningLine = table.Column<int>(type: "INTEGER", nullable: false),
                    SevereShortageLine = table.Column<int>(type: "INTEGER", nullable: false),
                    AutoApplyCooldownMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    DefaultNeedNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    Priority = table.Column<byte>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MonitoringStrategies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "NeighborHosts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Ip = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    Mac = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    HostName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    DiscoveredAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NeighborHosts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "NeighborSensors",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SensorId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    CabinetMac = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    DiscoveredAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NeighborSensors", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RecordWeightGoodsNums",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CabinetName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    WeightName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    SubCode = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    GoodsName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Specification = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Manufacturer = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    CurrentNum = table.Column<int>(type: "INTEGER", nullable: false),
                    ChangeNum = table.Column<int>(type: "INTEGER", nullable: false),
                    SensorId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    RecordTime = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecordWeightGoodsNums", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RepositoryTrees",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RpId = table.Column<int>(type: "INTEGER", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Type = table.Column<int>(type: "INTEGER", nullable: true),
                    ParentRpId = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RepositoryTrees", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SendedMacAndIps",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Mac = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    Ip = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    SentAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SendedMacAndIps", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SetAutoApplications",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Enabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    TimeMode = table.Column<int>(type: "INTEGER", nullable: false),
                    IntervalMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    ExecuteTimePoints = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    ExecuteWeekDays = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    LastExecuteTime = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SetAutoApplications", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SetBackLights",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    IsStartUp = table.Column<bool>(type: "INTEGER", nullable: false),
                    StartTime = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    EndTime = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SetBackLights", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SetSpdSyncTimeIntervals",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Enabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    IntervalMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    LastSyncTime = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SetSpdSyncTimeIntervals", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SystemConfigs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Key = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    BoolValue = table.Column<bool>(type: "INTEGER", nullable: true),
                    StringValue = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    NumberValue = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: true),
                    JsonValue = table.Column<string>(type: "TEXT", nullable: true),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemConfigs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UpdateCursors",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    CursorValue = table.Column<DateTime>(type: "TEXT", nullable: false),
                    LastSyncAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    LastSyncResult = table.Column<string>(type: "TEXT", nullable: true),
                    LastSyncCount = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UpdateCursors", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ApplyItemFails",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ApplyOrderFailId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SubCode = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    GoodsName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Quantity = table.Column<int>(type: "INTEGER", nullable: false),
                    FailReason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplyItemFails", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplyItemFails_ApplyOrderFails_ApplyOrderFailId",
                        column: x => x.ApplyOrderFailId,
                        principalTable: "ApplyOrderFails",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ApplyItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ApplyOrderId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SubCode = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    GoodsName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Quantity = table.Column<int>(type: "INTEGER", nullable: false),
                    HospId = table.Column<int>(type: "INTEGER", nullable: true),
                    ApplyState = table.Column<int>(type: "INTEGER", nullable: false),
                    AlarmState = table.Column<int>(type: "INTEGER", nullable: false),
                    WeightId = table.Column<int>(type: "INTEGER", nullable: true),
                    Location = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    RepositoryId = table.Column<int>(type: "INTEGER", nullable: false),
                    CabinetGroupId = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplyItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplyItems_ApplyOrders_ApplyOrderId",
                        column: x => x.ApplyOrderId,
                        principalTable: "ApplyOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Cabinets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CabinetGroupId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    SdCode = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    SdIp = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    SdType = table.Column<int>(type: "INTEGER", nullable: false),
                    Desc = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    BroadcastMac = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedBy = table.Column<string>(type: "TEXT", nullable: true),
                    UpdatedBy = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cabinets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cabinets_CabinetGroups_CabinetGroupId",
                        column: x => x.CabinetGroupId,
                        principalTable: "CabinetGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MonitoringStateLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    MonitoringItemId = table.Column<Guid>(type: "TEXT", nullable: false),
                    OldState = table.Column<int>(type: "INTEGER", nullable: true),
                    NewState = table.Column<int>(type: "INTEGER", nullable: false),
                    Severity = table.Column<int>(type: "INTEGER", nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Operator = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    ExtraData = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MonitoringStateLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MonitoringStateLogs_MonitoringItems_MonitoringItemId",
                        column: x => x.MonitoringItemId,
                        principalTable: "MonitoringItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Weights",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CabinetId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    SensorId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    SensorThreshold = table.Column<int>(type: "INTEGER", nullable: false),
                    Offset = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: false),
                    Scale = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: false),
                    UnitWeight = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: false),
                    TotalWeight = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: false),
                    Total = table.Column<int>(type: "INTEGER", nullable: false),
                    SubCode = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    WarnLimit = table.Column<int>(type: "INTEGER", nullable: false),
                    NeedNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    State = table.Column<bool>(type: "INTEGER", nullable: false),
                    ShowScreen = table.Column<int>(type: "INTEGER", nullable: false),
                    Desc = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Weights", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Weights_Cabinets_CabinetId",
                        column: x => x.CabinetId,
                        principalTable: "Cabinets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApplyItemFails_ApplyOrderFailId",
                table: "ApplyItemFails",
                column: "ApplyOrderFailId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplyItems_ApplyOrderId",
                table: "ApplyItems",
                column: "ApplyOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplyItems_SubCode",
                table: "ApplyItems",
                column: "SubCode");

            migrationBuilder.CreateIndex(
                name: "IX_ApplyOrderFails_CreatedAt",
                table: "ApplyOrderFails",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ApplyOrders_CabinetGroupId",
                table: "ApplyOrders",
                column: "CabinetGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplyOrders_Code",
                table: "ApplyOrders",
                column: "Code");

            migrationBuilder.CreateIndex(
                name: "IX_ApplyOrders_CreatedAt",
                table: "ApplyOrders",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ApplyOrders_State",
                table: "ApplyOrders",
                column: "State");

            migrationBuilder.CreateIndex(
                name: "IX_Cabinets_CabinetGroupId",
                table: "Cabinets",
                column: "CabinetGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Goods_SubCode",
                table: "Goods",
                column: "SubCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GoodsUnitWeights_SubCode",
                table: "GoodsUnitWeights",
                column: "SubCode");

            migrationBuilder.CreateIndex(
                name: "IX_IntegrationEndpoints_Name",
                table: "IntegrationEndpoints",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MonitoringItems_CabinetGroupId_SubCode",
                table: "MonitoringItems",
                columns: new[] { "CabinetGroupId", "SubCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MonitoringItems_IsInPool",
                table: "MonitoringItems",
                column: "IsInPool");

            migrationBuilder.CreateIndex(
                name: "IX_MonitoringItems_LifecycleState",
                table: "MonitoringItems",
                column: "LifecycleState");

            migrationBuilder.CreateIndex(
                name: "IX_MonitoringStateLogs_MonitoringItemId",
                table: "MonitoringStateLogs",
                column: "MonitoringItemId");

            migrationBuilder.CreateIndex(
                name: "IX_MonitoringStateLogs_OccurredAt",
                table: "MonitoringStateLogs",
                column: "OccurredAt");

            migrationBuilder.CreateIndex(
                name: "IX_MonitoringStrategies_CabinetGroupId_SubCode",
                table: "MonitoringStrategies",
                columns: new[] { "CabinetGroupId", "SubCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecordWeightGoodsNums_RecordTime",
                table: "RecordWeightGoodsNums",
                column: "RecordTime");

            migrationBuilder.CreateIndex(
                name: "IX_RecordWeightGoodsNums_SubCode",
                table: "RecordWeightGoodsNums",
                column: "SubCode");

            migrationBuilder.CreateIndex(
                name: "IX_RepositoryTrees_RpId",
                table: "RepositoryTrees",
                column: "RpId");

            migrationBuilder.CreateIndex(
                name: "IX_SystemConfigs_Key",
                table: "SystemConfigs",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UpdateCursors_Name",
                table: "UpdateCursors",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Weights_CabinetId",
                table: "Weights",
                column: "CabinetId");

            migrationBuilder.CreateIndex(
                name: "IX_Weights_CabinetId_SubCode",
                table: "Weights",
                columns: new[] { "CabinetId", "SubCode" });

            migrationBuilder.CreateIndex(
                name: "IX_Weights_SensorId",
                table: "Weights",
                column: "SensorId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApplyItemFails");

            migrationBuilder.DropTable(
                name: "ApplyItems");

            migrationBuilder.DropTable(
                name: "Goods");

            migrationBuilder.DropTable(
                name: "GoodsUnitWeights");

            migrationBuilder.DropTable(
                name: "IntegrationEndpoints");

            migrationBuilder.DropTable(
                name: "MonitoringStateLogs");

            migrationBuilder.DropTable(
                name: "MonitoringStrategies");

            migrationBuilder.DropTable(
                name: "NeighborHosts");

            migrationBuilder.DropTable(
                name: "NeighborSensors");

            migrationBuilder.DropTable(
                name: "RecordWeightGoodsNums");

            migrationBuilder.DropTable(
                name: "RepositoryTrees");

            migrationBuilder.DropTable(
                name: "SendedMacAndIps");

            migrationBuilder.DropTable(
                name: "SetAutoApplications");

            migrationBuilder.DropTable(
                name: "SetBackLights");

            migrationBuilder.DropTable(
                name: "SetSpdSyncTimeIntervals");

            migrationBuilder.DropTable(
                name: "SystemConfigs");

            migrationBuilder.DropTable(
                name: "UpdateCursors");

            migrationBuilder.DropTable(
                name: "Weights");

            migrationBuilder.DropTable(
                name: "ApplyOrderFails");

            migrationBuilder.DropTable(
                name: "ApplyOrders");

            migrationBuilder.DropTable(
                name: "MonitoringItems");

            migrationBuilder.DropTable(
                name: "Cabinets");

            migrationBuilder.DropTable(
                name: "CabinetGroups");
        }
    }
}
