using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Apply;
using LowValueCabinet.Domain.Entities.Integration;
using LowValueCabinet.Domain.Entities.Inventory;

namespace LowValueCabinet.Application.Interfaces;

/// <summary>
/// SPD 集成服务接口
/// </summary>
public interface ISpdService
{
    // ========================================
    // 仓库同步
    // ========================================

    /// <summary>
    /// 从 SPD 获取仓库树
    /// </summary>
    Task<Result<List<RepositoryTree>>> GetRepositoriesFromSpdAsync();

    /// <summary>
    /// 同步仓库到本地
    /// </summary>
    Task<Result<SyncResult>> SyncRepositoriesAsync();

    // ========================================
    // 商品同步
    // ========================================

    /// <summary>
    /// 从 SPD 获取全量商品
    /// </summary>
    Task<Result<List<Goods>>> GetAllGoodsFromSpdAsync();

    /// <summary>
    /// 从 SPD 获取增量商品
    /// </summary>
    Task<Result<List<Goods>>> GetGoodsIncrementalFromSpdAsync(DateTime startDate);

    /// <summary>
    /// 全量同步商品到本地
    /// </summary>
    Task<Result<SyncResult>> SyncAllGoodsAsync();

    /// <summary>
    /// 增量同步商品到本地
    /// </summary>
    Task<Result<SyncResult>> SyncGoodsIncrementalAsync();

    // ========================================
    // 申领单提交
    // ========================================

    /// <summary>
    /// 向 SPD 提交申领单
    /// </summary>
    Task<Result<string>> SubmitApplyOrderAsync(ApplyOrder order, IEnumerable<ApplyItem> items);

    // ========================================
    // 仓库绑定（SPD）
    // ========================================

    /// <summary>
    /// 绑定 SPD 仓库
    /// </summary>
    Task<Result> BindRepositoryAsync(int rpId, string sdCode, string sdIp, int sdType, string rpName);

    /// <summary>
    /// 解绑 SPD 仓库
    /// </summary>
    Task<Result> UnbindRepositoryAsync(string sdCode);

    /// <summary>
    /// 强制解绑 SPD 仓库（不依赖本地绑定记录）
    /// </summary>
    Task<Result> ForceUnbindRepositoryAsync(int rpId);

    // ========================================
    // 游标管理
    // ========================================

    /// <summary>
    /// 获取同步游标
    /// </summary>
    Task<UpdateCursor?> GetCursorAsync(string name);

    /// <summary>
    /// 更新同步游标
    /// </summary>
    Task<Result> UpdateCursorAsync(string name, DateTime cursorValue, string? result = null, int count = 0);
}

/// <summary>
/// 同步结果
/// </summary>
public class SyncResult
{
    public int AddedCount { get; set; }
    public int UpdatedCount { get; set; }
    public int DeletedCount { get; set; }
    public int TotalCount { get; set; }
    public DateTime SyncTime { get; set; } = DateTime.Now;
    public string? Message { get; set; }
}
