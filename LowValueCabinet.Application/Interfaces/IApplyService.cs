using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Apply;
using LowValueCabinet.Domain.Enums;

namespace LowValueCabinet.Application.Interfaces;

/// <summary>
/// 申领服务接口
/// </summary>
public interface IApplyService
{
    // ========================================
    // 自动申领
    // ========================================

    /// <summary>
    /// 自动申领缺货商品
    /// 根据触发模式从监控池中筛选候选项，按货架组分组生成申领单并提交到 SPD
    /// </summary>
    /// <param name="triggerMode">触发模式：0=预警线，1=时间，2=预警线+时间 AND</param>
    Task<Result<AutoApplyResult>> AutoApplyForShortageAsync(int triggerMode = 0);

    // ========================================
    // 手动申领
    // ========================================

    /// <summary>
    /// 手动申领指定的监控项
    /// </summary>
    /// <param name="monitoringItemIds">监控项 ID 列表</param>
    /// <param name="operatorName">操作人</param>
    Task<Result<ManualApplyResult>> ManualApplyForMonitoringItemsAsync(Guid[] monitoringItemIds, string? operatorName = null);

    /// <summary>
    /// 手动申领指定货架组的指定商品
    /// </summary>
    Task<Result<ApplyOrder>> ManualApplyAsync(int cabinetGroupId, string subCode, int quantity, string? operatorName = null);

    // ========================================
    // 申领单查询
    // ========================================

    /// <summary>
    /// 获取申领单列表
    /// </summary>
    Task<PagedResult<ApplyOrder>> GetApplyOrdersAsync(ApplyOrderFilter? filter = null, int pageIndex = 1, int pageSize = 20);

    /// <summary>
    /// 获取申领单详情
    /// </summary>
    Task<ApplyOrder?> GetApplyOrderByIdAsync(Guid applyOrderId);

    /// <summary>
    /// 获取申领单详情（包含明细）
    /// </summary>
    Task<ApplyOrder?> GetApplyOrderWithItemsAsync(Guid applyOrderId);

    // ========================================
    // 申领单操作
    // ========================================

    /// <summary>
    /// 重试提交失败的申领单
    /// </summary>
    Task<Result> RetrySubmitAsync(Guid applyOrderId);

    /// <summary>
    /// 标记申领单为已完成
    /// </summary>
    Task<Result> MarkAsCompletedAsync(Guid applyOrderId);

    /// <summary>
    /// 取消申领单
    /// </summary>
    Task<Result> CancelApplyOrderAsync(Guid applyOrderId);

    // ========================================
    // 申领明细操作
    // ========================================

    /// <summary>
    /// 标记申领明细为已补货
    /// </summary>
    Task<Result> MarkItemAsReplenishedAsync(Guid applyItemId);
}

/// <summary>
/// 申领单筛选条件
/// </summary>
public class ApplyOrderFilter
{
    public int? CabinetGroupId { get; set; }
    public ApplyOrderState? State { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public bool? IsAuto { get; set; }
}

/// <summary>
/// 自动申领结果
/// </summary>
public class AutoApplyResult
{
    /// <summary>
    /// 成功提交的申领单数量
    /// </summary>
    public int SuccessCount { get; set; }

    /// <summary>
    /// 失败的申领单数量
    /// </summary>
    public int FailedCount { get; set; }

    /// <summary>
    /// 跳过的监控项数量（不满足申领条件）
    /// </summary>
    public int SkippedCount { get; set; }

    /// <summary>
    /// 成功提交的申领单列表
    /// </summary>
    public List<ApplyOrder> SuccessOrders { get; set; } = new();

    /// <summary>
    /// 失败的申领单列表
    /// </summary>
    public List<ApplyOrder> FailedOrders { get; set; } = new();

    /// <summary>
    /// 错误消息列表
    /// </summary>
    public List<string> Errors { get; set; } = new();
}

/// <summary>
/// 手动申领结果
/// </summary>
public class ManualApplyResult
{
    /// <summary>
    /// 成功提交的申领单数量
    /// </summary>
    public int SuccessCount { get; set; }

    /// <summary>
    /// 失败的申领单数量
    /// </summary>
    public int FailedCount { get; set; }

    /// <summary>
    /// 成功提交的申领单列表
    /// </summary>
    public List<ApplyOrder> SuccessOrders { get; set; } = new();

    /// <summary>
    /// 失败的申领单列表
    /// </summary>
    public List<ApplyOrder> FailedOrders { get; set; } = new();

    /// <summary>
    /// 错误消息列表
    /// </summary>
    public List<string> Errors { get; set; } = new();
}
