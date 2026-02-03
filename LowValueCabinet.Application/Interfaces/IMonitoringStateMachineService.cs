using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Monitoring;
using LowValueCabinet.Domain.Enums;

namespace LowValueCabinet.Application.Interfaces;

/// <summary>
/// 监控状态机服务接口
/// 管理补货周期的状态转换：Normal → WarningPendingApply → WaitingReplenish → Replenished → Normal
/// </summary>
public interface IMonitoringStateMachineService
{
    /// <summary>
    /// 库存变化事件
    /// 根据策略计算严重程度，触发状态转换
    /// </summary>
    Task<Result> OnInventoryChangedAsync(int cabinetGroupId, string subCode, int currentTotal);

    /// <summary>
    /// 申领请求事件
    /// 成功：WarningPendingApply → WaitingReplenish
    /// 失败：WarningPendingApply → ApplyFailed
    /// </summary>
    Task<Result> OnApplyRequestedAsync(
        int cabinetGroupId,
        string subCode,
        bool success,
        bool isAuto,
        string? spdOrderNo = null,
        string? failureReason = null);

    /// <summary>
    /// 补货检测事件
    /// WaitingReplenish → Replenished
    /// </summary>
    Task<Result> OnReplenishDetectedAsync(int cabinetGroupId, string subCode, int replenishQuantity);

    /// <summary>
    /// 周期关闭事件
    /// Replenished → Normal（观察期结束或人工关闭）
    /// </summary>
    Task<Result> OnCycleClosedAsync(int cabinetGroupId, string subCode, bool isManual = false);

    /// <summary>
    /// 重试申领事件
    /// ApplyFailed → WarningPendingApply
    /// </summary>
    Task<Result> OnRetryApplyAsync(int cabinetGroupId, string subCode);

    /// <summary>
    /// 获取监控项的状态日志
    /// </summary>
    Task<IEnumerable<MonitoringStateLog>> GetStateLogsAsync(Guid monitoringItemId, int? limit = null);

    /// <summary>
    /// 计算严重程度
    /// </summary>
    Severity CalculateSeverity(int currentTotal, int warningLine, int severeShortageLine);
}
