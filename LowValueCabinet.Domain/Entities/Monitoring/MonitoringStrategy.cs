namespace LowValueCabinet.Domain.Entities.Monitoring;

/// <summary>
/// 监控策略（以货架组+商品编码为粒度）
/// </summary>
public class MonitoringStrategy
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
    /// 是否启用预警
    /// </summary>
    public bool IsWarningEnabled { get; set; } = true;

    /// <summary>
    /// 是否启用自动申领
    /// </summary>
    public bool IsAutoApplyEnabled { get; set; } = true;

    /// <summary>
    /// 预警线
    /// </summary>
    public int WarningLine { get; set; }

    /// <summary>
    /// 严重缺货线
    /// </summary>
    public int SevereShortageLine { get; set; }

    /// <summary>
    /// 自动申领冷却时间（分钟，已废弃：兼容历史字段）
    /// </summary>
    public int AutoApplyCooldownMinutes { get; set; } = 30;

    /// <summary>
    /// 默认补货数量（已废弃：兼容历史字段）
    /// </summary>
    public int DefaultNeedNumber { get; set; }

    /// <summary>
    /// 补货数量模式（0=固定数量，1=目标库存-当前库存）
    /// </summary>
    public int QuantityMode { get; set; }

    /// <summary>
    /// 固定申领数量（QuantityMode=0 时生效）
    /// </summary>
    public int FixedApplyQuantity { get; set; }

    /// <summary>
    /// 目标库存数量（QuantityMode=1 时生效）
    /// </summary>
    public int TargetStockQuantity { get; set; }

    /// <summary>
    /// 优先级（1=高，2=中，3=低）
    /// </summary>
    public byte Priority { get; set; } = 2;

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}
