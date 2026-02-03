using LowValueCabinet.Domain.Enums;

namespace LowValueCabinet.Domain.Entities.Apply;

/// <summary>
/// 申领单
/// </summary>
public class ApplyOrder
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
    /// 是否已提交到 SPD
    /// </summary>
    public bool IsSubmittedToSpd { get; set; }

    /// <summary>
    /// SPD 返回的单号
    /// </summary>
    public string? SpdOrderId { get; set; }

    /// <summary>
    /// 申领单状态
    /// </summary>
    public ApplyOrderState State { get; set; } = ApplyOrderState.Pending;

    /// <summary>
    /// 是否完成
    /// </summary>
    public bool Finished { get; set; }

    /// <summary>
    /// 失败原因
    /// </summary>
    public string? FailReason { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    // 导航属性
    public virtual ICollection<ApplyItem> Items { get; set; } = new List<ApplyItem>();
}
