namespace LowValueCabinet.Domain.Entities.Inventory;

/// <summary>
/// 货架组（科室级别的货架集合）
/// </summary>
public class CabinetGroup
{
    public int Id { get; set; }

    /// <summary>
    /// 货架组名称
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 货架组编码
    /// </summary>
    public string? Code { get; set; }

    /// <summary>
    /// 绑定的 SPD 仓库 ID
    /// </summary>
    public int RpId { get; set; }

    /// <summary>
    /// 绑定的仓库名称
    /// </summary>
    public string? BindRepName { get; set; }

    /// <summary>
    /// 位置描述
    /// </summary>
    public string? Location { get; set; }

    /// <summary>
    /// 科室名称
    /// </summary>
    public string? DepName { get; set; }

    /// <summary>
    /// 科室位置
    /// </summary>
    public string? DepLocation { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsActive { get; set; } = true;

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
    public virtual ICollection<Cabinet> Cabinets { get; set; } = new List<Cabinet>();
}
