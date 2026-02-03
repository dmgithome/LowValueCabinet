using LowValueCabinet.Domain.Enums;

namespace LowValueCabinet.Domain.Entities.Monitoring;

/// <summary>
/// 监控状态变更日志
/// </summary>
public class MonitoringStateLog
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// 监控单元 ID
    /// </summary>
    public Guid MonitoringItemId { get; set; }

    /// <summary>
    /// 旧状态
    /// </summary>
    public LifecycleState? OldState { get; set; }

    /// <summary>
    /// 新状态
    /// </summary>
    public LifecycleState NewState { get; set; }

    /// <summary>
    /// 严重程度
    /// </summary>
    public Severity Severity { get; set; }

    /// <summary>
    /// 发生时间
    /// </summary>
    public DateTime OccurredAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 变更原因
    /// </summary>
    public string? Reason { get; set; }

    /// <summary>
    /// 操作人
    /// </summary>
    public string? Operator { get; set; }

    /// <summary>
    /// 额外数据（JSON）
    /// </summary>
    public string? ExtraData { get; set; }

    // 导航属性
    public virtual MonitoringItem? MonitoringItem { get; set; }
}
