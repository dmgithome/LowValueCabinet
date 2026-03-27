using LowValueCabinet.Application.Common;
using LowValueCabinet.Domain.Entities.Settings;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace LowValueCabinet.Tests;

public class DatabaseInitializerTests
{
    [Fact]
    public async Task EnsureBaseSeedDataAsync_CreatesMissingRows_AndIsIdempotent()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var initializer = new DatabaseInitializer(
            context,
            NullLogger<DatabaseInitializer>.Instance,
            Options.Create(new SpdOptions
            {
                BaseUrl = "http://127.0.0.1:8888",
                Enabled = false,
                SyncIntervalMinutes = 60
            }));

        await initializer.EnsureBaseSeedDataAsync();
        await initializer.EnsureBaseSeedDataAsync();

        var debugPanelConfig = await context.SystemConfigs.SingleAsync(c => c.Key == SystemConfigKeys.UiDebugPanelEnabled);
        var backLightSetting = await context.SetBackLights.SingleAsync();
        var spdSyncSetting = await context.SetSpdSyncTimeIntervals.SingleAsync();
        var autoApplySetting = await context.SetAutoApplications.SingleAsync();
        var mqttSettings = await context.MqttSettings.SingleAsync();
        var endpoints = await context.IntegrationEndpoints.OrderBy(e => e.Name).ToListAsync();

        Assert.False(debugPanelConfig.BoolValue ?? true);
        Assert.Equal("是否开启前端请求调试窗口（全局开关）", debugPanelConfig.Description);

        Assert.False(backLightSetting.IsStartUp);
        Assert.False(spdSyncSetting.Enabled);
        Assert.Equal(60, spdSyncSetting.IntervalMinutes);

        Assert.False(autoApplySetting.Enabled);
        Assert.True(autoApplySetting.GlobalWarningEnabled);
        Assert.True(autoApplySetting.BlockRetriggerUntilReplenished);

        Assert.True(mqttSettings.LocalEnabled);
        Assert.Equal(1883, mqttSettings.LocalPort);
        Assert.False(mqttSettings.CentralEnabled);
        Assert.Equal(60, mqttSettings.SyncIntervalSeconds);
        Assert.Equal(5, mqttSettings.ReconnectIntervalSeconds);

        Assert.Equal(7, endpoints.Count);
        Assert.Contains(endpoints, e => e.Name == "商品字典" && e.Url == "http://127.0.0.1:8888/admin/foreign/sub/listGoods");
        Assert.Contains(endpoints, e => e.Name == "仓库列表" && e.Url == "http://127.0.0.1:8888/admin/foreign/repository/getAllRepositoryTree");
    }

    [Fact]
    public async Task EnsureStrategyConfigColumnsAsync_AddsMissingColumns_AndSupportsReadWrite()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"lvc-dbinit-{Guid.NewGuid():N}.db");
        try
        {
            await using (var rawConnection = new SqliteConnection($"Data Source={dbPath}"))
            {
                await rawConnection.OpenAsync();
                var command = rawConnection.CreateCommand();
                command.CommandText = """
                    CREATE TABLE SetAutoApplications (
                        Id INTEGER NOT NULL CONSTRAINT PK_SetAutoApplications PRIMARY KEY AUTOINCREMENT,
                        Enabled INTEGER NOT NULL,
                        TimeMode INTEGER NOT NULL,
                        IntervalMinutes INTEGER NOT NULL,
                        ExecuteTimePoints TEXT NULL,
                        ExecuteWeekDays TEXT NULL,
                        LastExecuteTime TEXT NULL,
                        CreatedAt TEXT NOT NULL,
                        UpdatedAt TEXT NOT NULL
                    );

                    CREATE TABLE MonitoringStrategies (
                        Id TEXT NOT NULL CONSTRAINT PK_MonitoringStrategies PRIMARY KEY,
                        CabinetGroupId INTEGER NOT NULL,
                        SubCode TEXT NOT NULL,
                        IsWarningEnabled INTEGER NOT NULL,
                        IsAutoApplyEnabled INTEGER NOT NULL,
                        WarningLine INTEGER NOT NULL,
                        SevereShortageLine INTEGER NOT NULL,
                        AutoApplyCooldownMinutes INTEGER NOT NULL,
                        DefaultNeedNumber INTEGER NOT NULL,
                        QuantityMode INTEGER NOT NULL,
                        Priority INTEGER NOT NULL,
                        CreatedAt TEXT NOT NULL,
                        UpdatedAt TEXT NOT NULL
                    );
                    """;
                await command.ExecuteNonQueryAsync();
            }

            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite($"Data Source={dbPath}")
                .Options;

            await using var context = new AppDbContext(options);
            var initializer = new DatabaseInitializer(
                context,
                NullLogger<DatabaseInitializer>.Instance,
                Options.Create(new SpdOptions()));

            await initializer.EnsureStrategyConfigColumnsAsync();
            await initializer.EnsureStrategyConfigColumnsAsync();

            Assert.True(await HasColumnAsync(context, "SetAutoApplications", "TriggerMode"));
            Assert.True(await HasColumnAsync(context, "SetAutoApplications", "GlobalWarningEnabled"));
            Assert.True(await HasColumnAsync(context, "SetAutoApplications", "BlockRetriggerUntilReplenished"));
            Assert.True(await HasColumnAsync(context, "MonitoringStrategies", "FixedApplyQuantity"));
            Assert.True(await HasColumnAsync(context, "MonitoringStrategies", "TargetStockQuantity"));

            context.SetAutoApplications.Add(new SetAutoApplication
            {
                GlobalWarningEnabled = true,
                Enabled = true,
                TriggerMode = 2,
                TimeMode = 1,
                IntervalMinutes = 30,
                ExecuteTimePoints = "09:00,18:00",
                ExecuteWeekDays = "1,3,5",
                BlockRetriggerUntilReplenished = true,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            });

            await context.SaveChangesAsync();

            var saved = await context.SetAutoApplications.AsNoTracking().SingleAsync();
            Assert.Equal(2, saved.TriggerMode);
            Assert.True(saved.GlobalWarningEnabled);
            Assert.True(saved.BlockRetriggerUntilReplenished);
        }
        finally
        {
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    private static async Task<bool> HasColumnAsync(AppDbContext context, string tableName, string columnName)
    {
        var connection = context.Database.GetDbConnection();
        var shouldClose = connection.State != System.Data.ConnectionState.Open;
        if (shouldClose)
        {
            await connection.OpenAsync();
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA table_info('{tableName}');";
            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }

        return false;
    }
}
