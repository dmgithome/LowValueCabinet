using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Entities.Apply;
using LowValueCabinet.Domain.Entities.Monitoring;
using LowValueCabinet.Domain.Enums;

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
    public DateTime UpdatedAt { get; set; }

    public UpdateMonitoringStrategyRequest Request { get; set; } = new();

    public bool IsApplyQuantityConfigured => Request.DefaultNeedNumber > 0;
}
