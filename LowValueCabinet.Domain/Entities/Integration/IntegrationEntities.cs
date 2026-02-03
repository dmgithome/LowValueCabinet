namespace LowValueCabinet.Domain.Entities.Integration;

/// <summary>
/// 更新游标（用于增量同步）
/// </summary>
public class UpdateCursor
{
    public int Id { get; set; }

    /// <summary>
    /// 游标名称（如 goods, repository）
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 游标值（通常是时间戳）
    /// </summary>
    public DateTime CursorValue { get; set; }

    /// <summary>
    /// 最后同步时间
    /// </summary>
    public DateTime LastSyncAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 最后同步结果
    /// </summary>
    public string? LastSyncResult { get; set; }

    /// <summary>
    /// 同步记录数
    /// </summary>
    public int LastSyncCount { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

/// <summary>
/// 集成端点配置
/// </summary>
public class IntegrationEndpoint
{
    public int Id { get; set; }

    /// <summary>
    /// 端点名称（如 商品字典, 仓库列表, 科室申领, 绑定仓库 等）
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// URL 地址
    /// </summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>
    /// 类型（SPD, CentralDB, ThirdSPD）
    /// </summary>
    public string? Type { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// 描述
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}
