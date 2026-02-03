namespace LowValueCabinet.Domain.Entities.Inventory;

/// <summary>
/// 货位（称重传感器）
/// </summary>
public class Weight
{
    public int Id { get; set; }

    /// <summary>
    /// 所属货柜 ID
    /// </summary>
    public int CabinetId { get; set; }

    /// <summary>
    /// 货位名称
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 传感器 ID
    /// </summary>
    public string? SensorId { get; set; }

    /// <summary>
    /// 传感器阈值
    /// </summary>
    public int SensorThreshold { get; set; }

    /// <summary>
    /// 偏移量
    /// </summary>
    public decimal Offset { get; set; }

    /// <summary>
    /// 比例系数
    /// </summary>
    public decimal Scale { get; set; } = 1;

    /// <summary>
    /// 单位重量（克）
    /// </summary>
    public decimal UnitWeight { get; set; }

    /// <summary>
    /// 总重量（克）
    /// </summary>
    public decimal TotalWeight { get; set; }

    /// <summary>
    /// 当前库存数量
    /// </summary>
    public int Total { get; set; }

    /// <summary>
    /// 绑定的商品编码
    /// </summary>
    public string? SubCode { get; set; }

    /// <summary>
    /// 预警线
    /// </summary>
    public int WarnLimit { get; set; }

    /// <summary>
    /// 目标补货量
    /// </summary>
    public int NeedNumber { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool State { get; set; } = true;

    /// <summary>
    /// 显示页面
    /// </summary>
    public int ShowScreen { get; set; }

    /// <summary>
    /// 状态描述（正常/异常/正在检测）
    /// </summary>
    public string? Desc { get; set; } = "正常";

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    // 导航属性
    public virtual Cabinet? Cabinet { get; set; }
}
