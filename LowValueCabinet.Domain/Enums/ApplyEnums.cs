namespace LowValueCabinet.Domain.Enums;

/// <summary>
/// 申领单状态
/// </summary>
public enum ApplyOrderState
{
    /// <summary>
    /// 待提交
    /// </summary>
    Pending = 0,

    /// <summary>
    /// 已提交
    /// </summary>
    Submitted = 1,

    /// <summary>
    /// 提交失败
    /// </summary>
    Failed = 2,

    /// <summary>
    /// 已完成
    /// </summary>
    Completed = 3
}

/// <summary>
/// 申领明细状态
/// </summary>
public enum ApplyItemState
{
    /// <summary>
    /// 未申领
    /// </summary>
    NotApplied = 0,

    /// <summary>
    /// 已申领
    /// </summary>
    Applied = 1,

    /// <summary>
    /// 已完成
    /// </summary>
    Completed = 2,

    /// <summary>
    /// 失败
    /// </summary>
    Failed = 3
}

/// <summary>
/// 预警状态
/// </summary>
public enum AlarmStateEnum
{
    /// <summary>
    /// 缺货中
    /// </summary>
    Shortage = 0,

    /// <summary>
    /// 已补货
    /// </summary>
    Replenished = 1,

    /// <summary>
    /// 无效
    /// </summary>
    Invalid = 2
}
