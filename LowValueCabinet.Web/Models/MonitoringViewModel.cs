using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Entities.Apply;
using LowValueCabinet.Domain.Entities.Monitoring;
using LowValueCabinet.Domain.Enums;
using System.Globalization;

namespace LowValueCabinet.Web.Models;

/// <summary>
/// 监控中心视图模型
/// </summary>
public class MonitoringViewModel
{
    /// <summary>
    /// 所有监控项
    /// </summary>
    public IEnumerable<MonitoringItem> AllItems { get; set; } = new List<MonitoringItem>();

    /// <summary>
    /// 预警和缺货项
    /// </summary>
    public IEnumerable<MonitoringItem> AlertItems { get; set; } = new List<MonitoringItem>();

    /// <summary>
    /// 申领单列表
    /// </summary>
    public IEnumerable<ApplyOrder> ApplyOrders { get; set; } = new List<ApplyOrder>();

    /// <summary>
    /// 等待补货的监控项
    /// </summary>
    public IEnumerable<MonitoringItem> ReplenishItems { get; set; } = new List<MonitoringItem>();

    /// <summary>
    /// 监控策略列表（行内编辑）
    /// </summary>
    public IEnumerable<MonitoringStrategyRowViewModel> StrategyItems { get; set; } = new List<MonitoringStrategyRowViewModel>();

    /// <summary>
    /// 策略页货架组筛选
    /// </summary>
    public int? StrategyCabinetGroupId { get; set; }

    /// <summary>
    /// 自动申领全局设置
    /// </summary>
    public AutoApplySettingsViewModel AutoApplySetting { get; set; } = new();

    /// <summary>
    /// 最近一次申领失败原因（按监控项 ID 聚合）
    /// </summary>
    public Dictionary<Guid, string> LatestFailureReasonsByItemId { get; set; } = new();

    /// <summary>
    /// 自动申领最后执行时间（展示）
    /// </summary>
    public string AutoApplyLastExecuteTimeDisplay =>
        AutoApplySetting.LastExecuteTime.HasValue
            ? AutoApplySetting.LastExecuteTime.Value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            : "暂无";

    /// <summary>
    /// 默认激活 Tab
    /// </summary>
    public string ActiveTab { get; set; } = "overview";

    /// <summary>
    /// 正常数量
    /// </summary>
    public int NormalCount => AllItems.Count(m => m.Severity == Severity.Normal);

    /// <summary>
    /// 预警数量
    /// </summary>
    public int WarningCount => AllItems.Count(m => m.Severity == Severity.Warning);

    /// <summary>
    /// 严重缺货数量
    /// </summary>
    public int SevereShortageCount => AllItems.Count(m => m.Severity == Severity.SevereShortage);

    /// <summary>
    /// 货架组选项
    /// </summary>
    public IEnumerable<CabinetGroupOption> CabinetGroups { get; set; } = new List<CabinetGroupOption>();

    public string? GetLatestFailureReason(Guid monitoringItemId)
    {
        return LatestFailureReasonsByItemId.TryGetValue(monitoringItemId, out var reason)
            ? reason
            : null;
    }
}

/// <summary>
/// 货架组选项
/// </summary>
public class CabinetGroupOption
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

/// <summary>
/// 策略行视图模型
/// </summary>
public class MonitoringStrategyRowViewModel
{
    public int CabinetGroupId { get; set; }
    public string CabinetGroupName { get; set; } = string.Empty;
    public string SubCode { get; set; } = string.Empty;
    public string GoodsName { get; set; } = string.Empty;
    public string? GoodsSpec { get; set; }
    public string? GoodsManufacturer { get; set; }
    public string? GoodsUnit { get; set; }
    public string? SellPkgUnit { get; set; }
    public string? SellPkgSpec { get; set; }
    public int? SellPkgUnitNum { get; set; }
    public int CurrentTotal { get; set; }
    public int RawApplyQuantityPreview { get; set; }
    public int RoundedApplyQuantityPreview { get; set; }
    public DateTime UpdatedAt { get; set; }

    public UpdateMonitoringStrategyRequest Request { get; set; } = new();

    public bool IsApplyQuantityConfigured =>
        Request.QuantityMode == 0
            ? Request.FixedApplyQuantity > 0
            : Request.TargetStockQuantity > 0;
}

/// <summary>
/// 自动申领全局设置视图模型
/// </summary>
public class AutoApplySettingsViewModel
{
    public bool GlobalWarningEnabled { get; set; } = true;
    public bool Enabled { get; set; }
    public int TriggerMode { get; set; }
    public string? ExecuteTimePoints { get; set; }
    public string? ExecuteWeekDays { get; set; }
    public bool BlockRetriggerUntilReplenished { get; set; } = true;
    public DateTime? LastExecuteTime { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

/// <summary>
/// 实时更新自动申领设置请求
/// </summary>
public sealed class UpdateAutoApplySettingsRequest
{
    public bool GlobalWarningEnabled { get; set; } = true;
    public bool Enabled { get; set; }
    public int TriggerMode { get; set; }
    public string? ExecuteTimePoints { get; set; }
    public string? ExecuteWeekDays { get; set; }
    public bool BlockRetriggerUntilReplenished { get; set; } = true;
}

/// <summary>
/// 实时更新策略请求
/// </summary>
public sealed class UpdateStrategyRealtimeRequest
{
    public int CabinetGroupId { get; set; }
    public string SubCode { get; set; } = string.Empty;
    public UpdateMonitoringStrategyRequest Request { get; set; } = new();
}

/// <summary>
/// 实时保存统一响应
/// </summary>
public sealed class RealtimeSaveResponse
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public DateTime? UpdatedAt { get; init; }
    public Dictionary<string, string> FieldErrors { get; init; } = new();

    public static RealtimeSaveResponse Ok(string message, DateTime? updatedAt = null)
    {
        return new RealtimeSaveResponse
        {
            Success = true,
            Message = message,
            UpdatedAt = updatedAt
        };
    }

    public static RealtimeSaveResponse Fail(string message, IReadOnlyDictionary<string, string>? fieldErrors = null)
    {
        var response = new RealtimeSaveResponse
        {
            Success = false,
            Message = message
        };

        if (fieldErrors != null)
        {
            foreach (var (key, value) in fieldErrors)
            {
                response.FieldErrors[key] = value;
            }
        }

        return response;
    }
}
