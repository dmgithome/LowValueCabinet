namespace LowValueCabinet.Domain.Entities.Inventory;

/// <summary>
/// SPD 仓库树
/// </summary>
public class RepositoryTree
{
    public int Id { get; set; }

    /// <summary>
    /// SPD 仓库 ID
    /// </summary>
    public int RpId { get; set; }

    /// <summary>
    /// 仓库编码
    /// </summary>
    public string? Code { get; set; }

    /// <summary>
    /// 仓库名称
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// 仓库类型
    /// </summary>
    public int? Type { get; set; }

    /// <summary>
    /// 父仓库 ID
    /// </summary>
    public int ParentRpId { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}
