using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Apply;
using LowValueCabinet.Domain.Entities.Monitoring;
using LowValueCabinet.Domain.Enums;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LowValueCabinet.Infrastructure.Services;

/// <summary>
/// 申领服务实现
/// </summary>
public class ApplyService : IApplyService
{
    private readonly AppDbContext _context;
    private readonly ILogger<ApplyService> _logger;
    private readonly IMonitoringPoolService _monitoringPoolService;
    private readonly IMonitoringStateMachineService _monitoringStateMachineService;
    private readonly ISpdService _spdService;

    public ApplyService(
        AppDbContext context,
        ILogger<ApplyService> logger,
        IMonitoringPoolService monitoringPoolService,
        IMonitoringStateMachineService monitoringStateMachineService,
        ISpdService spdService)
    {
        _context = context;
        _logger = logger;
        _monitoringPoolService = monitoringPoolService;
        _monitoringStateMachineService = monitoringStateMachineService;
        _spdService = spdService;
    }

    // ========================================
    // 自动申领
    // ========================================

    public async Task<Result<AutoApplyResult>> AutoApplyForShortageAsync(int triggerMode = 0)
    {
        var result = new AutoApplyResult();

        try
        {
            var autoApplySettings = await _context.SetAutoApplications
                .AsNoTracking()
                .FirstOrDefaultAsync();

            var globalWarningEnabled = autoApplySettings?.GlobalWarningEnabled ?? true;
            var blockRetriggerUntilReplenished = autoApplySettings?.BlockRetriggerUntilReplenished ?? true;

            // 1. 根据触发模式筛选候选监控项
            var candidates = await GetAutoApplyCandidatesAsync(
                triggerMode,
                globalWarningEnabled,
                blockRetriggerUntilReplenished,
                result.Errors);
            if (!candidates.Any())
            {
                _logger.LogInformation("自动申领：没有需要申领的监控项（触发模式={TriggerMode}）", triggerMode);
                return Result.Success(result);
            }

            _logger.LogInformation("自动申领：找到 {Count} 个候选监控项（触发模式={TriggerMode}）",
                candidates.Count, triggerMode);

            // 2. 按货架组分组
            var groupedCandidates = candidates.GroupBy(c => c.CabinetGroupId);
            var cabinetGroupIds = groupedCandidates.Select(g => g.Key).ToList();
            var cabinetGroups = await _context.CabinetGroups
                .Where(c => cabinetGroupIds.Contains(c.Id))
                .ToListAsync();
            var cabinetGroupMap = cabinetGroups.ToDictionary(c => c.Id);

            foreach (var group in groupedCandidates)
            {
                var cabinetGroupId = group.Key;
                var items = group.ToList();

                // 检查货架组是否绑定了 SPD 仓库
                if (!cabinetGroupMap.TryGetValue(cabinetGroupId, out var cabinetGroup) || cabinetGroup.RpId <= 0)
                {
                    var errorMsg = $"货架组 {cabinetGroupId} 未绑定 SPD 仓库，跳过申领";
                    _logger.LogWarning(errorMsg);
                    result.Errors.Add(errorMsg);
                    result.SkippedCount += items.Count;
                    continue;
                }

                // 3. 创建申领单
                var order = await CreateApplyOrderAsync(cabinetGroup, items, isAuto: true);

                // 4. 提交到 SPD
                var submitResult = await SubmitOrderToSpdAsync(order, isAuto: true);
                if (submitResult.IsSuccess)
                {
                    result.SuccessCount++;
                    result.SuccessOrders.Add(order);
                }
                else
                {
                    var failureMessage = $"货架组 {cabinetGroupId} 申领单 {order.Code}: {submitResult.ErrorMessage ?? "提交失败"}";
                    result.FailedCount++;
                    result.FailedOrders.Add(order);
                    result.Errors.Add(failureMessage);
                }
            }

            _logger.LogInformation(
                "自动申领完成：成功 {SuccessCount}，失败 {FailedCount}，跳过 {SkippedCount}",
                result.SuccessCount, result.FailedCount, result.SkippedCount);

            return Result.Success(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "自动申领发生异常");
            result.Errors.Add(ex.Message);
            return Result.Failure<AutoApplyResult>($"自动申领失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 获取自动申领候选监控项
    /// </summary>
    /// <param name="triggerMode">触发模式：0=预警线，1=时间，2=预警线+时间 AND</param>
    private async Task<List<MonitoringItem>> GetAutoApplyCandidatesAsync(
        int triggerMode,
        bool globalWarningEnabled,
        bool blockRetriggerUntilReplenished,
        ICollection<string>? errors)
    {
        if (!globalWarningEnabled)
        {
            _logger.LogInformation("自动申领跳过：全局预警开关已关闭");
            return new List<MonitoringItem>();
        }

        List<MonitoringItem> monitoringItems;

        if (triggerMode == 1)
        {
            // 时间触发：是否允许重触发由全局开关控制
            if (blockRetriggerUntilReplenished)
            {
                monitoringItems = await _context.MonitoringItems
                    .Where(m => m.IsInPool
                        && (m.LifecycleState == LifecycleState.WarningPendingApply
                            || m.LifecycleState == LifecycleState.ApplyFailed))
                    .ToListAsync();
            }
            else
            {
                monitoringItems = await _context.MonitoringItems
                    .Where(m => m.IsInPool)
                    .ToListAsync();
            }
        }
        else if (triggerMode == 0 || triggerMode == 2)
        {
            // 预警线触发：必须处于缺货严重程度
            if (blockRetriggerUntilReplenished)
            {
                monitoringItems = await _context.MonitoringItems
                    .Where(m => m.IsInPool
                        && m.Severity != Severity.Normal
                        && (m.LifecycleState == LifecycleState.WarningPendingApply
                            || m.LifecycleState == LifecycleState.ApplyFailed))
                    .ToListAsync();
            }
            else
            {
                monitoringItems = await _context.MonitoringItems
                    .Where(m => m.IsInPool
                        && m.Severity != Severity.Normal)
                    .ToListAsync();
            }
        }
        else
        {
            _logger.LogWarning("自动申领触发模式无效: {TriggerMode}", triggerMode);
            return new List<MonitoringItem>();
        }

        if (!monitoringItems.Any())
        {
            return new List<MonitoringItem>();
        }

        var groupIds = monitoringItems.Select(m => m.CabinetGroupId).Distinct().ToList();
        var subCodes = monitoringItems.Select(m => m.SubCode).Distinct().ToList();

        var strategyList = await _context.MonitoringStrategies
            .Where(s => groupIds.Contains(s.CabinetGroupId) && subCodes.Contains(s.SubCode))
            .ToListAsync();

        var strategyMap = strategyList.ToDictionary(s => (s.CabinetGroupId, s.SubCode));
        var goodsMap = await _context.Goods
            .Where(g => subCodes.Contains(g.SubCode))
            .ToDictionaryAsync(g => g.SubCode);

        var candidates = new List<MonitoringItem>();

        foreach (var item in monitoringItems)
        {
            strategyMap.TryGetValue((item.CabinetGroupId, item.SubCode), out var strategy);
            if (strategy == null)
            {
                continue;
            }

            if (!strategy.IsWarningEnabled || !strategy.IsAutoApplyEnabled)
            {
                continue;
            }

            goodsMap.TryGetValue(item.SubCode, out var goods);
            var calculation = ApplyQuantityCalculator.Calculate(strategy, item.CurrentTotal, goods?.SellPkgUnitNum);

            if (!calculation.IsConfigured)
            {
                var message = BuildApplyQuantityNotConfiguredMessage(item.SubCode);
                _logger.LogWarning(
                    "自动申领跳过监控项 {CabinetGroupId}/{SubCode}: {Message}",
                    item.CabinetGroupId,
                    item.SubCode,
                    message);
                errors?.Add($"货架组 {item.CabinetGroupId} 商品 {item.SubCode}: {message}");
                continue;
            }

            if (calculation.RoundedQuantity <= 0)
            {
                _logger.LogDebug(
                    "自动申领跳过监控项 {CabinetGroupId}/{SubCode}：计算后申领数量 <= 0（Raw={Raw}, Rounded={Rounded}）",
                    item.CabinetGroupId,
                    item.SubCode,
                    calculation.RawQuantity,
                    calculation.RoundedQuantity);
                continue;
            }

            candidates.Add(item);
        }

        return candidates;
    }

    // ========================================
    // 手动申领
    // ========================================

    public async Task<Result<ManualApplyResult>> ManualApplyForMonitoringItemsAsync(
        Guid[] monitoringItemIds, string? operatorName = null)
    {
        var result = new ManualApplyResult();

        try
        {
            // 获取监控项
            var monitoringItems = await _context.MonitoringItems
                .Where(m => monitoringItemIds.Contains(m.Id))
                .ToListAsync();

            if (!monitoringItems.Any())
            {
                return Result.Failure<ManualApplyResult>("未找到指定的监控项");
            }

            // 验证状态
            var invalidItems = monitoringItems
                .Where(m => m.LifecycleState != LifecycleState.WarningPendingApply
                    && m.LifecycleState != LifecycleState.ApplyFailed)
                .ToList();

            if (invalidItems.Any())
            {
                var invalidSubCodes = string.Join(", ", invalidItems.Select(i => i.SubCode));
                result.Errors.Add($"以下商品状态不允许申领: {invalidSubCodes}");
            }

            // 过滤出可申领的项
            var validItems = monitoringItems
                .Where(m => m.LifecycleState == LifecycleState.WarningPendingApply
                    || m.LifecycleState == LifecycleState.ApplyFailed)
                .ToList();

            if (!validItems.Any())
            {
                return Result.Failure<ManualApplyResult>("没有可申领的监控项");
            }

            // 按货架组分组
            var groupedItems = validItems.GroupBy(m => m.CabinetGroupId);
            var cabinetGroupIds = groupedItems.Select(g => g.Key).ToList();
            var cabinetGroups = await _context.CabinetGroups
                .Where(c => cabinetGroupIds.Contains(c.Id))
                .ToListAsync();
            var cabinetGroupMap = cabinetGroups.ToDictionary(c => c.Id);

            foreach (var group in groupedItems)
            {
                var cabinetGroupId = group.Key;
                var items = group.ToList();

                if (!cabinetGroupMap.TryGetValue(cabinetGroupId, out var cabinetGroup) || cabinetGroup.RpId <= 0)
                {
                    var errorMsg = $"货架组 {cabinetGroupId} 未绑定 SPD 仓库";
                    result.Errors.Add(errorMsg);
                    result.FailedCount++;
                    continue;
                }

                // 创建申领单
                var order = await CreateApplyOrderAsync(cabinetGroup, items, isAuto: false, operatorName);

                // 提交到 SPD
                var submitResult = await SubmitOrderToSpdAsync(order, isAuto: false);
                if (submitResult.IsSuccess)
                {
                    result.SuccessCount++;
                    result.SuccessOrders.Add(order);
                }
                else
                {
                    var failureMessage = $"货架组 {cabinetGroupId} 申领单 {order.Code}: {submitResult.ErrorMessage ?? "提交失败"}";
                    result.FailedCount++;
                    result.FailedOrders.Add(order);
                    result.Errors.Add(failureMessage);
                }
            }

            _logger.LogInformation(
                "手动申领完成：成功 {SuccessCount}，失败 {FailedCount}",
                result.SuccessCount, result.FailedCount);

            return Result.Success(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "手动申领发生异常");
            return Result.Failure<ManualApplyResult>($"手动申领失败: {ex.Message}");
        }
    }

    public async Task<Result<ApplyOrder>> ManualApplyAsync(
        int cabinetGroupId, string subCode, int quantity, string? operatorName = null)
    {
        try
        {
            if (quantity <= 0)
                return Result.Failure<ApplyOrder>(BuildApplyQuantityNotConfiguredMessage(subCode));

            var cabinetGroup = await _context.CabinetGroups.FindAsync(cabinetGroupId);
            if (cabinetGroup == null)
                return Result.Failure<ApplyOrder>("货架组不存在");

            if (cabinetGroup.RpId <= 0)
                return Result.Failure<ApplyOrder>("货架组未绑定 SPD 仓库");

            var goods = await _context.Goods.FirstOrDefaultAsync(g => g.SubCode == subCode);
            if (goods == null)
                return Result.Failure<ApplyOrder>("商品不存在");

            // 创建申领单
            var order = new ApplyOrder
            {
                Code = GenerateOrderCode(),
                CabinetGroupId = cabinetGroupId,
                RepositoryId = cabinetGroup.RpId,
                ApplyType = 1, // 手动申领
                Comment = $"手动申领 - {operatorName ?? "系统"}",
                State = ApplyOrderState.Pending,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };

            var item = new ApplyItem
            {
                ApplyOrderId = order.Id,
                SubCode = subCode,
                GoodsName = goods.Name,
                Quantity = quantity,
                HospId = goods.HospId,
                CabinetGroupId = cabinetGroupId,
                RepositoryId = cabinetGroup.RpId,
                ApplyState = ApplyItemState.NotApplied,
                AlarmState = AlarmStateEnum.Shortage,
                CreatedAt = DateTime.Now
            };

            order.Items.Add(item);
            _context.ApplyOrders.Add(order);
            await _context.SaveChangesAsync();

            // 提交到 SPD
            var submitResult = await SubmitOrderToSpdAsync(order, isAuto: false);
            if (!submitResult.IsSuccess)
            {
                return Result.Failure<ApplyOrder>(submitResult.ErrorMessage ?? "提交 SPD 失败");
            }

            return Result.Success(order);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "手动申领失败");
            return Result.Failure<ApplyOrder>($"手动申领失败: {ex.Message}");
        }
    }

    // ========================================
    // 申领单查询
    // ========================================

    public async Task<PagedResult<ApplyOrder>> GetApplyOrdersAsync(
        ApplyOrderFilter? filter = null, int pageIndex = 1, int pageSize = 20)
    {
        var query = _context.ApplyOrders.AsQueryable();

        if (filter != null)
        {
            if (filter.CabinetGroupId.HasValue)
                query = query.Where(o => o.CabinetGroupId == filter.CabinetGroupId.Value);

            if (filter.State.HasValue)
                query = query.Where(o => o.State == filter.State.Value);

            if (filter.StartDate.HasValue)
                query = query.Where(o => o.CreatedAt >= filter.StartDate.Value);

            if (filter.EndDate.HasValue)
                query = query.Where(o => o.CreatedAt <= filter.EndDate.Value);

            if (filter.IsAuto.HasValue)
            {
                if (filter.IsAuto.Value)
                    query = query.Where(o => o.Comment != null && o.Comment.Contains("自动申领"));
                else
                    query = query.Where(o => o.Comment == null || !o.Comment.Contains("自动申领"));
            }
        }

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(o => o.CreatedAt)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<ApplyOrder>(items, totalCount, pageIndex, pageSize);
    }

    public async Task<ApplyOrder?> GetApplyOrderByIdAsync(Guid applyOrderId)
    {
        return await _context.ApplyOrders.FindAsync(applyOrderId);
    }

    public async Task<ApplyOrder?> GetApplyOrderWithItemsAsync(Guid applyOrderId)
    {
        return await _context.ApplyOrders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == applyOrderId);
    }

    // ========================================
    // 申领单操作
    // ========================================

    public async Task<Result> RetrySubmitAsync(Guid applyOrderId)
    {
        var order = await _context.ApplyOrders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == applyOrderId);

        if (order == null)
            return Result.Failure("申领单不存在");

        if (order.State != ApplyOrderState.Failed)
            return Result.Failure("只能重试失败的申领单");

        // 重置状态
        order.State = ApplyOrderState.Pending;
        order.FailReason = null;
        order.UpdatedAt = DateTime.Now;

        foreach (var item in order.Items)
        {
            item.ApplyState = ApplyItemState.NotApplied;
        }

        await _context.SaveChangesAsync();

        // 重新提交
        var isAuto = order.Comment?.Contains("自动申领") ?? false;
        return await SubmitOrderToSpdAsync(order, isAuto);
    }

    public async Task<Result> MarkAsCompletedAsync(Guid applyOrderId)
    {
        var order = await _context.ApplyOrders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == applyOrderId);

        if (order == null)
            return Result.Failure("申领单不存在");

        order.State = ApplyOrderState.Completed;
        order.Finished = true;
        order.UpdatedAt = DateTime.Now;

        foreach (var item in order.Items)
        {
            item.ApplyState = ApplyItemState.Completed;
            item.AlarmState = AlarmStateEnum.Replenished;
        }

        await _context.SaveChangesAsync();

        _logger.LogInformation("申领单 {OrderCode} 已标记为完成", order.Code);
        return Result.Success();
    }

    public async Task<Result> CancelApplyOrderAsync(Guid applyOrderId)
    {
        var order = await _context.ApplyOrders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == applyOrderId);

        if (order == null)
            return Result.Failure("申领单不存在");

        if (order.State == ApplyOrderState.Completed)
            return Result.Failure("已完成的申领单无法取消");

        if (order.IsSubmittedToSpd)
            return Result.Failure("已提交到 SPD 的申领单无法取消");

        _context.ApplyOrders.Remove(order);
        await _context.SaveChangesAsync();

        _logger.LogInformation("申领单 {OrderCode} 已取消", order.Code);
        return Result.Success();
    }

    // ========================================
    // 申领明细操作
    // ========================================

    public async Task<Result> MarkItemAsReplenishedAsync(Guid applyItemId)
    {
        var item = await _context.ApplyItems
            .Include(i => i.ApplyOrder)
            .FirstOrDefaultAsync(i => i.Id == applyItemId);

        if (item == null)
            return Result.Failure("申领明细不存在");

        item.ApplyState = ApplyItemState.Completed;
        item.AlarmState = AlarmStateEnum.Replenished;

        // 检查是否所有明细都已完成
        var order = item.ApplyOrder;
        if (order != null)
        {
            var allCompleted = await _context.ApplyItems
                .Where(i => i.ApplyOrderId == order.Id)
                .AllAsync(i => i.ApplyState == ApplyItemState.Completed);

            if (allCompleted)
            {
                order.State = ApplyOrderState.Completed;
                order.Finished = true;
                order.UpdatedAt = DateTime.Now;
            }
        }

        await _context.SaveChangesAsync();

        _logger.LogInformation("申领明细 {SubCode} 已标记为已补货", item.SubCode);
        return Result.Success();
    }

    // ========================================
    // 私有方法
    // ========================================

    /// <summary>
    /// 创建申领单
    /// </summary>
    private async Task<ApplyOrder> CreateApplyOrderAsync(
        Domain.Entities.Inventory.CabinetGroup cabinetGroup,
        List<MonitoringItem> monitoringItems,
        bool isAuto,
        string? operatorName = null)
    {
        var order = new ApplyOrder
        {
            Code = GenerateOrderCode(),
            CabinetGroupId = cabinetGroup.Id,
            RepositoryId = cabinetGroup.RpId,
            ApplyType = isAuto ? 0 : 1,
            Comment = isAuto ? "自动申领 - 商品缺货" : $"手动申领 - {operatorName ?? "系统"}",
            State = ApplyOrderState.Pending,
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };

        var subCodes = monitoringItems.Select(m => m.SubCode).Distinct().ToList();
        var goodsMap = await _context.Goods
            .Where(g => subCodes.Contains(g.SubCode))
            .ToDictionaryAsync(g => g.SubCode);

        var strategyMap = await _context.MonitoringStrategies
            .Where(s => s.CabinetGroupId == cabinetGroup.Id && subCodes.Contains(s.SubCode))
            .ToDictionaryAsync(s => (s.CabinetGroupId, s.SubCode));

        foreach (var monitoringItem in monitoringItems)
        {
            goodsMap.TryGetValue(monitoringItem.SubCode, out var goods);
            strategyMap.TryGetValue((monitoringItem.CabinetGroupId, monitoringItem.SubCode), out var strategy);

            if (strategy == null)
            {
                _logger.LogWarning(
                    "创建申领单时跳过商品 {CabinetGroupId}/{SubCode}: {Message}",
                    monitoringItem.CabinetGroupId,
                    monitoringItem.SubCode,
                    BuildApplyQuantityNotConfiguredMessage(monitoringItem.SubCode));
                continue;
            }

            var calculation = ApplyQuantityCalculator.Calculate(strategy, monitoringItem.CurrentTotal, goods?.SellPkgUnitNum);
            if (!calculation.IsConfigured)
            {
                _logger.LogWarning(
                    "创建申领单时跳过商品 {CabinetGroupId}/{SubCode}: {Error}",
                    monitoringItem.CabinetGroupId,
                    monitoringItem.SubCode,
                    calculation.ErrorMessage ?? BuildApplyQuantityNotConfiguredMessage(monitoringItem.SubCode));
                continue;
            }

            if (calculation.RoundedQuantity <= 0)
            {
                _logger.LogDebug(
                    "创建申领单时跳过商品 {CabinetGroupId}/{SubCode}：计算后申领数量 <= 0（Raw={Raw}, Rounded={Rounded}）",
                    monitoringItem.CabinetGroupId,
                    monitoringItem.SubCode,
                    calculation.RawQuantity,
                    calculation.RoundedQuantity);
                continue;
            }

            var item = new ApplyItem
            {
                ApplyOrderId = order.Id,
                SubCode = monitoringItem.SubCode,
                GoodsName = goods?.Name,
                Quantity = calculation.RoundedQuantity,
                HospId = goods?.HospId,
                CabinetGroupId = cabinetGroup.Id,
                RepositoryId = cabinetGroup.RpId,
                ApplyState = ApplyItemState.NotApplied,
                AlarmState = AlarmStateEnum.Shortage,
                CreatedAt = DateTime.Now
            };

            order.Items.Add(item);
        }

        if (!order.Items.Any())
            throw new InvalidOperationException("没有可申领的商品，请先配置申领数量");

        _context.ApplyOrders.Add(order);
        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "创建申领单 {OrderCode}，货架组 {CabinetGroupId}，包含 {ItemCount} 个商品",
            order.Code, cabinetGroup.Id, order.Items.Count);

        return order;
    }

    /// <summary>
    /// 提交申领单到 SPD
    /// </summary>
    private async Task<Result> SubmitOrderToSpdAsync(ApplyOrder order, bool isAuto)
    {
        try
        {
            // 调用 SPD 服务提交
            var spdResult = await _spdService.SubmitApplyOrderAsync(order, order.Items);

            if (spdResult.IsSuccess)
            {
                // 更新申领单状态
                order.State = ApplyOrderState.Submitted;
                order.IsSubmittedToSpd = true;
                order.SpdOrderId = spdResult.Data;
                order.UpdatedAt = DateTime.Now;

                foreach (var item in order.Items)
                {
                    item.ApplyState = ApplyItemState.Applied;
                }

                await _context.SaveChangesAsync();

                // 通知状态机
                foreach (var item in order.Items)
                {
                    await _monitoringStateMachineService.OnApplyRequestedAsync(
                        order.CabinetGroupId,
                        item.SubCode,
                        success: true,
                        isAuto: isAuto,
                        spdOrderNo: order.SpdOrderId);
                }

                _logger.LogInformation(
                    "申领单 {OrderCode} 提交成功，SPD 单号: {SpdOrderId}",
                    order.Code, order.SpdOrderId);

                return Result.Success();
            }
            else
            {
                // 更新失败状态
                order.State = ApplyOrderState.Failed;
                order.FailReason = spdResult.ErrorMessage;
                order.UpdatedAt = DateTime.Now;

                foreach (var item in order.Items)
                {
                    item.ApplyState = ApplyItemState.Failed;
                }

                await _context.SaveChangesAsync();

                // 保存失败记录
                await SaveFailedOrderAsync(order, spdResult.ErrorMessage);

                // 通知状态机
                foreach (var item in order.Items)
                {
                    await _monitoringStateMachineService.OnApplyRequestedAsync(
                        order.CabinetGroupId,
                        item.SubCode,
                        success: false,
                        isAuto: isAuto,
                        failureReason: spdResult.ErrorMessage);
                }

                _logger.LogWarning(
                    "申领单 {OrderCode} 提交失败: {Reason}",
                    order.Code, spdResult.ErrorMessage);

                return Result.Failure(spdResult.ErrorMessage ?? "提交 SPD 失败");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "提交申领单 {OrderCode} 到 SPD 时发生异常", order.Code);

            order.State = ApplyOrderState.Failed;
            order.FailReason = ex.Message;
            order.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();
            await SaveFailedOrderAsync(order, ex.Message);

            return Result.Failure($"提交异常: {ex.Message}");
        }
    }

    /// <summary>
    /// 保存失败的申领单记录
    /// </summary>
    private async Task SaveFailedOrderAsync(ApplyOrder order, string? failReason)
    {
        var failOrder = new ApplyOrderFail
        {
            Code = order.Code,
            Comment = order.Comment,
            FailReason = failReason,
            CreatedAt = DateTime.Now
        };

        foreach (var item in order.Items)
        {
            failOrder.Items.Add(new ApplyItemFail
            {
                ApplyOrderFailId = failOrder.Id,
                SubCode = item.SubCode,
                GoodsName = item.GoodsName,
                FailReason = failReason
            });
        }

        _context.ApplyOrderFails.Add(failOrder);
        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// 生成申领单编号
    /// </summary>
    private static string GenerateOrderCode()
    {
        return $"KSSL{DateTime.Now:yyyyMMddHHmmssfff}";
    }

    private static string BuildApplyQuantityNotConfiguredMessage(string subCode)
    {
        return $"商品 {subCode} 的申领数量未配置，请先在监控中心-策略配置中维护申领数量";
    }
}
