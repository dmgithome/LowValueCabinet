namespace LowValueCabinet.Domain.Entities.Inventory;

/// <summary>
/// 商品单位重量（用于称重计算）
/// </summary>
public class GoodsUnitWeight
{
    public long Id { get; set; }

    /// <summary>
    /// 商品编码
    /// </summary>
    public string SubCode { get; set; } = string.Empty;

    /// <summary>
    /// 单位重量（克）
    /// </summary>
    public decimal UnitWeight { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}
