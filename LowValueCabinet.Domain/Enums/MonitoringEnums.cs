namespace LowValueCabinet.Domain.Enums;

/// <summary>
/// 监控生命周期状态
/// </summary>
public enum LifecycleState
{
    /// <summary>
    /// 正常（库存充足）
    /// </summary>
    Normal = 0,

    /// <summary>
    /// 预警待申领（已触发预警，等待申领）
    /// </summary>
    WarningPendingApply = 1,

    /// <summary>
    /// 等待补货（已申领，等待补货到位）
    /// </summary>
    WaitingReplenish = 2,

    /// <summary>
    /// 已补货（补货完成，观察期）
    /// </summary>
    Replenished = 3,

    /// <summary>
    /// 申领失败
    /// </summary>
    ApplyFailed = 4
}

/// <summary>
/// 严重程度
/// </summary>
public enum Severity
{
    /// <summary>
    /// 正常
    /// </summary>
    Normal = 0,

    /// <summary>
    /// 预警
    /// </summary>
    Warning = 1,

    /// <summary>
    /// 严重缺货
    /// </summary>
    SevereShortage = 2
}
