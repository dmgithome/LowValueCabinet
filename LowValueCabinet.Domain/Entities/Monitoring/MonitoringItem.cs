using LowValueCabinet.Domain.Enums;

namespace LowValueCabinet.Domain.Entities.Monitoring;

/// <summary>
/// 监控单元（以货架组+商品编码为粒度）
/// </summary>
public class MonitoringItem
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// 货架组 ID
    /// </summary>
    public int CabinetGroupId { get; set; }

    /// <summary>
    /// 商品编码
    /// </summary>
    public string SubCode { get; set; } = string.Empty;

    /// <summary>
    /// 当前总库存
    /// </summary>
    public int CurrentTotal { get; set; }

    /// <summary>
    /// 生命周期状态
    /// </summary>
    public LifecycleState LifecycleState { get; set; } = LifecycleState.Normal;

    /// <summary>
    /// 严重程度
    /// </summary>
    public Severity Severity { get; set; } = Severity.Normal;

    /// <summary>
    /// 是否在监控池中
    /// </summary>
    public bool IsInPool { get; set; } = true;

    /// <summary>
    /// 入池时间
    /// </summary>
    public DateTime? EnterPoolAt { get; set; }

    /// <summary>
    /// 出池时间
    /// </summary>
    public DateTime? ExitPoolAt { get; set; }

    /// <summary>
    /// 最后状态变更时间
    /// </summary>
    public DateTime LastStateChangedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 最后申领时间
    /// </summary>
    public DateTime? LastApplyAt { get; set; }

    /// <summary>
    /// 最后补货时间
    /// </summary>
    public DateTime? LastReplenishedAt { get; set; }

    /// <summary>
    /// 最后申领类型（0=手动，1=自动）
    /// </summary>
    public byte? LastApplyType { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    // 导航属性
    public virtual ICollection<MonitoringStateLog> StateLogs { get; set; } = new List<MonitoringStateLog>();
}
