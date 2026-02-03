using LowValueCabinet.Domain.Enums;

namespace LowValueCabinet.Domain.Entities.Apply;

/// <summary>
/// 申领明细
/// </summary>
public class ApplyItem
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// 申领单 ID
    /// </summary>
    public Guid ApplyOrderId { get; set; }

    /// <summary>
    /// 商品编码
    /// </summary>
    public string SubCode { get; set; } = string.Empty;

    /// <summary>
    /// 商品名称
    /// </summary>
    public string? GoodsName { get; set; }

    /// <summary>
    /// 申领数量
    /// </summary>
    public int Quantity { get; set; }

    /// <summary>
    /// 医院 ID
    /// </summary>
    public int? HospId { get; set; }

    /// <summary>
    /// 申领状态
    /// </summary>
    public ApplyItemState ApplyState { get; set; } = ApplyItemState.NotApplied;

    /// <summary>
    /// 预警状态
    /// </summary>
    public AlarmStateEnum AlarmState { get; set; } = AlarmStateEnum.Shortage;

    /// <summary>
    /// 货位 ID
    /// </summary>
    public int? WeightId { get; set; }

    /// <summary>
    /// 位置描述
    /// </summary>
    public string? Location { get; set; }

    /// <summary>
    /// 仓库 ID
    /// </summary>
    public int RepositoryId { get; set; }

    /// <summary>
    /// 货架组 ID
    /// </summary>
    public int CabinetGroupId { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    // 导航属性
    public virtual ApplyOrder? ApplyOrder { get; set; }
}
