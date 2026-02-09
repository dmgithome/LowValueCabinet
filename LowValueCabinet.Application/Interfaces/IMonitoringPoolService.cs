using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Monitoring;

namespace LowValueCabinet.Application.Interfaces;

/// <summary>
/// 监控池服务接口
/// 管理 (货架组, SubCode) 粒度的监控项
/// </summary>
public interface IMonitoringPoolService
{
    /// <summary>
    /// 确保监控项存在（货位绑定时调用）
    /// 若不存在则创建 MonitoringItem + 默认 MonitoringStrategy
    /// </summary>
    Task<Result<MonitoringItem>> EnsureMonitoringItemAsync(int cabinetGroupId, string subCode);

    /// <summary>
    /// 停用监控项（最后一个货位解绑时调用）
    /// </summary>
    Task<Result> DeactivateMonitoringItemAsync(int cabinetGroupId, string subCode);

    /// <summary>
    /// 更新当前总库存
    /// </summary>
    Task<Result> UpdateCurrentTotalAsync(int cabinetGroupId, string subCode, int currentTotal);

    /// <summary>
    /// 获取监控项
    /// </summary>
    Task<MonitoringItem?> GetMonitoringItemAsync(int cabinetGroupId, string subCode);

    /// <summary>
    /// 获取所有活跃的监控项
    /// </summary>
    Task<IEnumerable<MonitoringItem>> GetActiveMonitoringItemsAsync();

    /// <summary>
    /// 获取指定货架组的所有监控项
    /// </summary>
    Task<IEnumerable<MonitoringItem>> GetMonitoringItemsByCabinetGroupAsync(int cabinetGroupId);

    /// <summary>
    /// 获取监控策略
    /// </summary>
    Task<MonitoringStrategy?> GetStrategyAsync(int cabinetGroupId, string subCode);

    /// <summary>
    /// 更新监控策略
    /// </summary>
    Task<Result> UpdateStrategyAsync(int cabinetGroupId, string subCode, UpdateMonitoringStrategyRequest request);
}

/// <summary>
/// 监控策略更新请求
/// </summary>
public sealed class UpdateMonitoringStrategyRequest
{
    public bool IsWarningEnabled { get; set; }
    public bool IsAutoApplyEnabled { get; set; }
    public int WarningLine { get; set; }
    public int SevereShortageLine { get; set; }
    public int AutoApplyCooldownMinutes { get; set; }
    public int DefaultNeedNumber { get; set; }
    public int QuantityMode { get; set; }
}
