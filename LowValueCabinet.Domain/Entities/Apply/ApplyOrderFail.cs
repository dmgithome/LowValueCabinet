using LowValueCabinet.Domain.Enums;

namespace LowValueCabinet.Domain.Entities.Apply;

/// <summary>
/// 申领单失败记录
/// </summary>
public class ApplyOrderFail
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// 申领单编号
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// 货架组 ID
    /// </summary>
    public int CabinetGroupId { get; set; }

    /// <summary>
    /// 仓库 ID
    /// </summary>
    public int RepositoryId { get; set; }

    /// <summary>
    /// 申领类型
    /// </summary>
    public int ApplyType { get; set; }

    /// <summary>
    /// 备注
    /// </summary>
    public string? Comment { get; set; }

    /// <summary>
    /// 失败原因
    /// </summary>
    public string? FailReason { get; set; }

    /// <summary>
    /// 请求数据（JSON）
    /// </summary>
    public string? RequestData { get; set; }

    /// <summary>
    /// 响应数据（JSON）
    /// </summary>
    public string? ResponseData { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    // 导航属性
    public virtual ICollection<ApplyItemFail> Items { get; set; } = new List<ApplyItemFail>();
}

/// <summary>
/// 申领明细失败记录
/// </summary>
public class ApplyItemFail
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// 失败申领单 ID
    /// </summary>
    public Guid ApplyOrderFailId { get; set; }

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
    /// 失败原因
    /// </summary>
    public string? FailReason { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    // 导航属性
    public virtual ApplyOrderFail? ApplyOrderFail { get; set; }
}
