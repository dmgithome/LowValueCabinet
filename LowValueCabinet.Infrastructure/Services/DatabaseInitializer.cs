using LowValueCabinet.Application.Common;
using LowValueCabinet.Domain.Entities.Integration;
using LowValueCabinet.Domain.Entities.Settings;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Data;
using System.Data.Common;

namespace LowValueCabinet.Infrastructure.Services;

/// <summary>
/// 数据库初始化服务
/// 负责在应用启动时初始化默认配置
/// </summary>
public class DatabaseInitializer
{
    private readonly AppDbContext _context;
    private readonly ILogger<DatabaseInitializer> _logger;
    private readonly SpdOptions _spdOptions;

    public DatabaseInitializer(
        AppDbContext context,
        ILogger<DatabaseInitializer> logger,
        IOptions<SpdOptions> spdOptions)
    {
        _context = context;
        _logger = logger;
        _spdOptions = spdOptions.Value;
    }

    /// <summary>
    /// 启动期补齐基础种子数据（仅补缺失项，不覆盖用户已维护的配置）。
    /// </summary>
    public async Task EnsureBaseSeedDataAsync(bool includeDefaultSpdEndpoints = true)
    {
        var now = DateTime.Now;
        var createdCount = 0;

        if (!await _context.SystemConfigs.AnyAsync(c => c.Key == SystemConfigKeys.UiDebugPanelEnabled))
        {
            _context.SystemConfigs.Add(new SystemConfig
            {
                Key = SystemConfigKeys.UiDebugPanelEnabled,
                BoolValue = false,
                Description = "是否开启前端请求调试窗口（全局开关）",
                CreatedAt = now,
                UpdatedAt = now
            });
            createdCount++;
        }

        if (!await _context.SetBackLights.AnyAsync())
        {
            _context.SetBackLights.Add(new SetBackLight
            {
                IsStartUp = false,
                CreatedAt = now,
                UpdatedAt = now
            });
            createdCount++;
        }

        if (!await _context.SetSpdSyncTimeIntervals.AnyAsync())
        {
            _context.SetSpdSyncTimeIntervals.Add(new SetSPDSyncTimeInterval
            {
                Enabled = _spdOptions.Enabled,
                IntervalMinutes = _spdOptions.SyncIntervalMinutes,
                CreatedAt = now,
                UpdatedAt = now
            });
            createdCount++;
        }

        if (!await _context.SetAutoApplications.AnyAsync())
        {
            _context.SetAutoApplications.Add(new SetAutoApplication
            {
                GlobalWarningEnabled = true,
                Enabled = false,
                TriggerMode = 0,
                TimeMode = 0,
                IntervalMinutes = 30,
                BlockRetriggerUntilReplenished = true,
                CreatedAt = now,
                UpdatedAt = now
            });
            createdCount++;
        }

        if (!await _context.MqttSettings.AnyAsync())
        {
            _context.MqttSettings.Add(new MqttSettings
            {
                LocalEnabled = true,
                LocalPort = 1883,
                CentralEnabled = false,
                CentralPort = 1883,
                SyncIntervalSeconds = 60,
                ReconnectIntervalSeconds = 5,
                CreatedAt = now,
                UpdatedAt = now
            });
            createdCount++;
        }

        if (createdCount > 0)
        {
            await _context.SaveChangesAsync();
            _logger.LogInformation("初始化了 {Count} 项基础种子数据", createdCount);
        }

        if (includeDefaultSpdEndpoints)
        {
            await InitializeDefaultEndpointsAsync();
        }
    }

    /// <summary>
    /// 初始化默认 SPD 端点配置
    /// </summary>
    public async Task InitializeDefaultEndpointsAsync()
    {
        var existingEndpoints = await _context.IntegrationEndpoints.ToListAsync();

        // 定义默认端点
        var defaultEndpoints = new List<(string Name, string Path, string Description)>
        {
            ("商品字典", _spdOptions.GoodsPath, "SPD 商品字典接口"),
            ("仓库列表", _spdOptions.RepositoryPath, "SPD 仓库列表接口"),
            ("科室申领", _spdOptions.SubmitOrderPath, "SPD 科室申领接口"),
            ("绑定仓库", _spdOptions.BindRepositoryPath, "SPD 绑定仓库接口"),
            ("解绑仓库", _spdOptions.UnbindRepositoryPath, "SPD 解绑仓库接口"),
            ("登录接口", _spdOptions.LoginPath, "SPD 登录接口"),
            ("库存查询", _spdOptions.QueryStockPath, "SPD 库存查询接口"),
        };

        var addedCount = 0;

        foreach (var (name, path, description) in defaultEndpoints)
        {
            // 检查是否已存在
            if (existingEndpoints.Any(e => e.Name == name))
                continue;

            // 构建完整 URL（如果有 BaseUrl）
            var url = string.IsNullOrEmpty(_spdOptions.BaseUrl) || string.IsNullOrEmpty(path)
                ? string.Empty
                : $"{_spdOptions.BaseUrl.TrimEnd('/')}{path}";

            var endpoint = new IntegrationEndpoint
            {
                Name = name,
                Url = url,
                Type = "SPD",
                Description = description,
                IsEnabled = true
            };

            _context.IntegrationEndpoints.Add(endpoint);
            addedCount++;
        }

        if (addedCount > 0)
        {
            await _context.SaveChangesAsync();
            _logger.LogInformation("初始化了 {Count} 个默认 SPD 端点配置", addedCount);
        }
    }

    /// <summary>
    /// 批量更新 SPD 端点的 BaseUrl
    /// </summary>
    public async Task UpdateSpdBaseUrlAsync(string newBaseUrl)
    {
        if (string.IsNullOrEmpty(newBaseUrl))
            return;

        var endpoints = await _context.IntegrationEndpoints
            .Where(e => e.Type == "SPD")
            .ToListAsync();

        // 端点名称到路径的映射
        var pathMap = new Dictionary<string, string>
        {
            { "商品字典", _spdOptions.GoodsPath },
            { "仓库列表", _spdOptions.RepositoryPath },
            { "科室申领", _spdOptions.SubmitOrderPath },
            { "绑定仓库", _spdOptions.BindRepositoryPath },
            { "解绑仓库", _spdOptions.UnbindRepositoryPath },
            { "登录接口", _spdOptions.LoginPath },
            { "库存查询", _spdOptions.QueryStockPath },
        };

        var updatedCount = 0;
        var baseUrl = newBaseUrl.TrimEnd('/');

        foreach (var endpoint in endpoints)
        {
            if (pathMap.TryGetValue(endpoint.Name, out var path) && !string.IsNullOrEmpty(path))
            {
                endpoint.Url = $"{baseUrl}{path}";
                endpoint.UpdatedAt = DateTime.Now;
                updatedCount++;
            }
        }

        if (updatedCount > 0)
        {
            await _context.SaveChangesAsync();
            _logger.LogInformation("批量更新了 {Count} 个 SPD 端点的 BaseUrl 为 {BaseUrl}", updatedCount, baseUrl);
        }
    }

    /// <summary>
    /// 兼容历史数据库：若 SetAutoApplications 缺少 TriggerMode 列则自动补齐。
    /// </summary>
    public async Task EnsureAutoApplyTriggerModeColumnAsync(CancellationToken cancellationToken = default)
    {
        var connection = _context.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await EnsureColumnAsync(
                connection,
                tableName: "SetAutoApplications",
                columnName: "TriggerMode",
                columnDefinition: "INTEGER NOT NULL DEFAULT 0",
                warningMessage: "检测到历史数据库缺少 SetAutoApplications.TriggerMode 列，已自动补齐。",
                cancellationToken);
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }

    /// <summary>
    /// 兼容历史数据库：补齐策略配置二次重构所需列并执行回填。
    /// </summary>
    public async Task EnsureStrategyConfigColumnsAsync(CancellationToken cancellationToken = default)
    {
        var connection = _context.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await EnsureColumnAsync(
                connection,
                tableName: "SetAutoApplications",
                columnName: "TriggerMode",
                columnDefinition: "INTEGER NOT NULL DEFAULT 0",
                warningMessage: "检测到历史数据库缺少 SetAutoApplications.TriggerMode 列，已自动补齐。",
                cancellationToken);

            await EnsureColumnAsync(
                connection,
                tableName: "SetAutoApplications",
                columnName: "GlobalWarningEnabled",
                columnDefinition: "INTEGER NOT NULL DEFAULT 1",
                warningMessage: "检测到历史数据库缺少 SetAutoApplications.GlobalWarningEnabled 列，已自动补齐。",
                cancellationToken);

            await EnsureColumnAsync(
                connection,
                tableName: "SetAutoApplications",
                columnName: "BlockRetriggerUntilReplenished",
                columnDefinition: "INTEGER NOT NULL DEFAULT 1",
                warningMessage: "检测到历史数据库缺少 SetAutoApplications.BlockRetriggerUntilReplenished 列，已自动补齐。",
                cancellationToken);

            await EnsureColumnAsync(
                connection,
                tableName: "MonitoringStrategies",
                columnName: "FixedApplyQuantity",
                columnDefinition: "INTEGER NOT NULL DEFAULT 0",
                warningMessage: "检测到历史数据库缺少 MonitoringStrategies.FixedApplyQuantity 列，已自动补齐。",
                cancellationToken);

            await EnsureColumnAsync(
                connection,
                tableName: "MonitoringStrategies",
                columnName: "TargetStockQuantity",
                columnDefinition: "INTEGER NOT NULL DEFAULT 0",
                warningMessage: "检测到历史数据库缺少 MonitoringStrategies.TargetStockQuantity 列，已自动补齐。",
                cancellationToken);

            await BackfillStrategyQuantityColumnsAsync(connection, cancellationToken);
            await BackfillAutoApplyGlobalColumnsAsync(connection, cancellationToken);
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }

    private static async Task<bool> HasColumnAsync(
        DbConnection connection,
        string tableName,
        string columnName,
        CancellationToken cancellationToken)
    {
        await using var checkCommand = connection.CreateCommand();
        checkCommand.CommandText = $"PRAGMA table_info('{tableName}');";

        await using var reader = await checkCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private async Task EnsureColumnAsync(
        DbConnection connection,
        string tableName,
        string columnName,
        string columnDefinition,
        string warningMessage,
        CancellationToken cancellationToken)
    {
        if (await HasColumnAsync(connection, tableName, columnName, cancellationToken))
        {
            return;
        }

        await using var alterCommand = connection.CreateCommand();
        alterCommand.CommandText = $"ALTER TABLE {tableName} ADD COLUMN {columnName} {columnDefinition};";
        await alterCommand.ExecuteNonQueryAsync(cancellationToken);
        _logger.LogWarning(warningMessage);
    }

    private static async Task BackfillStrategyQuantityColumnsAsync(
        DbConnection connection,
        CancellationToken cancellationToken)
    {
        await using var updateCommand = connection.CreateCommand();
        updateCommand.CommandText = """
            UPDATE MonitoringStrategies
            SET
                FixedApplyQuantity = CASE
                    WHEN QuantityMode = 0 AND (FixedApplyQuantity IS NULL OR FixedApplyQuantity = 0)
                    THEN COALESCE(DefaultNeedNumber, 0)
                    ELSE FixedApplyQuantity
                END,
                TargetStockQuantity = CASE
                    WHEN QuantityMode = 1 AND (TargetStockQuantity IS NULL OR TargetStockQuantity = 0)
                    THEN COALESCE(DefaultNeedNumber, 0)
                    ELSE TargetStockQuantity
                END;
            """;

        await updateCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task BackfillAutoApplyGlobalColumnsAsync(
        DbConnection connection,
        CancellationToken cancellationToken)
    {
        await using var updateCommand = connection.CreateCommand();
        updateCommand.CommandText = """
            UPDATE SetAutoApplications
            SET
                GlobalWarningEnabled = CASE
                    WHEN GlobalWarningEnabled IS NULL THEN 1
                    ELSE GlobalWarningEnabled
                END,
                BlockRetriggerUntilReplenished = CASE
                    WHEN BlockRetriggerUntilReplenished IS NULL THEN 1
                    ELSE BlockRetriggerUntilReplenished
                END;
            """;

        await updateCommand.ExecuteNonQueryAsync(cancellationToken);
    }
}
