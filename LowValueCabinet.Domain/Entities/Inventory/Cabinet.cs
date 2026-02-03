namespace LowValueCabinet.Domain.Entities.Inventory;

/// <summary>
/// 货柜（物理柜体）
/// </summary>
public class Cabinet
{
    public int Id { get; set; }

    /// <summary>
    /// 所属货架组 ID
    /// </summary>
    public int CabinetGroupId { get; set; }

    /// <summary>
    /// 货柜名称
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 设备编码
    /// </summary>
    public string? SdCode { get; set; }

    /// <summary>
    /// 设备 IP 地址
    /// </summary>
    public string? SdIp { get; set; }

    /// <summary>
    /// 设备类型
    /// </summary>
    public int SdType { get; set; }

    /// <summary>
    /// 状态描述（正常/异常/正在检测）
    /// </summary>
    public string? Desc { get; set; } = "正常";

    /// <summary>
    /// 广播 MAC 地址
    /// </summary>
    public string? BroadcastMac { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 创建人
    /// </summary>
    public string? CreatedBy { get; set; }

    /// <summary>
    /// 更新人
    /// </summary>
    public string? UpdatedBy { get; set; }

    // 导航属性
    public virtual CabinetGroup? CabinetGroup { get; set; }
    public virtual ICollection<Weight> Weights { get; set; } = new List<Weight>();
}
