namespace LowValueCabinet.Domain.Entities.Inventory;

/// <summary>
/// 库存变化记录
/// </summary>
public class RecordWeightGoodsNum
{
    public long Id { get; set; }

    /// <summary>
    /// 货柜名称
    /// </summary>
    public string? CabinetName { get; set; }

    /// <summary>
    /// 货位名称
    /// </summary>
    public string? WeightName { get; set; }

    /// <summary>
    /// 商品编码
    /// </summary>
    public string? SubCode { get; set; }

    /// <summary>
    /// 商品名称
    /// </summary>
    public string? GoodsName { get; set; }

    /// <summary>
    /// 规格
    /// </summary>
    public string? Specification { get; set; }

    /// <summary>
    /// 生产厂家
    /// </summary>
    public string? Manufacturer { get; set; }

    /// <summary>
    /// 当前数量
    /// </summary>
    public int CurrentNum { get; set; }

    /// <summary>
    /// 变化数量
    /// </summary>
    public int ChangeNum { get; set; }

    /// <summary>
    /// 传感器 ID
    /// </summary>
    public string? SensorId { get; set; }

    /// <summary>
    /// 记录时间
    /// </summary>
    public DateTime RecordTime { get; set; } = DateTime.Now;
}
