namespace LowValueCabinet.Domain.Entities.Inventory;

/// <summary>
/// 商品字典（来自 SPD 同步）
/// </summary>
public class Goods
{
    public long Id { get; set; }

    /// <summary>
    /// 商品编码（唯一标识）
    /// </summary>
    public string SubCode { get; set; } = string.Empty;

    /// <summary>
    /// 商品名称
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 规格
    /// </summary>
    public string? Spec { get; set; }

    /// <summary>
    /// 品牌
    /// </summary>
    public string? Brand { get; set; }

    /// <summary>
    /// 单位
    /// </summary>
    public string? Unit { get; set; }

    /// <summary>
    /// 供应商
    /// </summary>
    public string? Supplier { get; set; }

    /// <summary>
    /// 生产厂家
    /// </summary>
    public string? Manufacturer { get; set; }

    /// <summary>
    /// SPD 商品主键
    /// </summary>
    public long? SpmId { get; set; }

    /// <summary>
    /// SPD 规格 ID
    /// </summary>
    public long SpsId { get; set; }

    /// <summary>
    /// 主编码
    /// </summary>
    public string? MainCode { get; set; }

    /// <summary>
    /// 采购包装规格
    /// </summary>
    public string? ProcPkgSpec { get; set; }

    /// <summary>
    /// 采购包装数量
    /// </summary>
    public double? ProcPkgUnitNum { get; set; }

    /// <summary>
    /// 采购包装单位
    /// </summary>
    public string? ProcPkgUnit { get; set; }

    /// <summary>
    /// 销售包装规格
    /// </summary>
    public string? SellPkgSpec { get; set; }

    /// <summary>
    /// 销售包装数量
    /// </summary>
    public double? SellPkgUnitNum { get; set; }

    /// <summary>
    /// 销售包装单位
    /// </summary>
    public string? SellPkgUnit { get; set; }

    /// <summary>
    /// 医院 ID
    /// </summary>
    public int? HospId { get; set; }

    /// <summary>
    /// 单位重量（克）
    /// </summary>
    public decimal UnitWeight { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; } = true;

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
}
