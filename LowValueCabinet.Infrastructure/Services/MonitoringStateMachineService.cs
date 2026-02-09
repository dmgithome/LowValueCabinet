using System.Text.Json;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Monitoring;
using LowValueCabinet.Domain.Enums;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LowValueCabinet.Infrastructure.Services;

/// <summary>
/// 监控状态机服务实现
/// 管理补货周期的状态转换：Normal → WarningPendingApply → WaitingReplenish → Replenished → Normal
/// </summary>
public class MonitoringStateMachineService : IMonitoringStateMachineService
{
    private readonly AppDbContext _context;
    private readonly ILogger<MonitoringStateMachineService> _logger;

    public MonitoringStateMachineService(AppDbContext context, ILogger<MonitoringStateMachineService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<Result> OnInventoryChangedAsync(int cabinetGroupId, string subCode, int currentTotal)
    {
        var item = await _context.MonitoringItems
            .FirstOrDefaultAsync(m => m.CabinetGroupId == cabinetGroupId && m.SubCode == subCode);

        if (item == null || !item.IsInPool)
            return Result.Failure("监控项不存在或不在池中");

        var strategy = await _context.MonitoringStrategies
            .FirstOrDefaultAsync(s => s.CabinetGroupId == cabinetGroupId && s.SubCode == subCode);

        if (strategy == null)
            return Result.Failure("监控策略不存在");

        var autoApplySetting = await _context.SetAutoApplications
            .AsNoTracking()
            .FirstOrDefaultAsync();
        var globalWarningEnabled = autoApplySetting?.GlobalWarningEnabled ?? true;

        // 计算新的严重程度
        var newSeverity = CalculateSeverity(currentTotal, strategy.WarningLine, strategy.SevereShortageLine);
        var oldState = item.LifecycleState;
        var oldSeverity = item.Severity;

        // 更新严重程度
        item.Severity = newSeverity;
        item.CurrentTotal = currentTotal;
        item.UpdatedAt = DateTime.Now;

        // 状态转换逻辑
        LifecycleState? newState = null;
        string? reason = null;

        switch (item.LifecycleState)
        {
            case LifecycleState.Normal:
                // Normal → WarningPendingApply（首次跌破预警线）
                if (newSeverity >= Severity.Warning && strategy.IsWarningEnabled && globalWarningEnabled)
                {
                    newState = LifecycleState.WarningPendingApply;
                    reason = $"库存 {currentTotal} 低于预警线 {strategy.WarningLine}";
                }
                break;

            case LifecycleState.Replenished:
                // Replenished 状态下，如果库存再次跌破预警线，重新进入 WarningPendingApply
                if (newSeverity >= Severity.Warning && strategy.IsWarningEnabled && globalWarningEnabled)
                {
                    newState = LifecycleState.WarningPendingApply;
                    reason = $"补货后库存 {currentTotal} 再次低于预警线 {strategy.WarningLine}";
                }
                // 如果库存恢复正常，可以关闭周期
                else if (newSeverity == Severity.Normal)
                {
                    // 保持 Replenished 状态，等待观察期结束或手动关闭
                }
                break;

            case LifecycleState.ApplyFailed:
                // ApplyFailed 状态下，严重程度变化时更新，但不自动转换状态
                // 需要手动重试或人工干预
                break;

            case LifecycleState.WarningPendingApply:
            case LifecycleState.WaitingReplenish:
                // 这些状态下只更新严重程度，不改变状态
                break;
        }

        // 执行状态转换
        if (newState.HasValue && newState.Value != oldState)
        {
            item.LifecycleState = newState.Value;
            item.LastStateChangedAt = DateTime.Now;

            // 记录状态日志
            AddStateLog(item.Id, oldState, newState.Value, newSeverity, reason);

            _logger.LogInformation(
                "监控状态变更: CabinetGroupId={CabinetGroupId}, SubCode={SubCode}, {OldState} → {NewState}, Severity={Severity}, Reason={Reason}",
                cabinetGroupId, subCode, oldState, newState.Value, newSeverity, reason);
        }
        else if (oldSeverity != newSeverity)
        {
            // 严重程度变化但状态未变，也记录日志
            _logger.LogDebug(
                "监控严重程度变更: CabinetGroupId={CabinetGroupId}, SubCode={SubCode}, Severity: {OldSeverity} → {NewSeverity}",
                cabinetGroupId, subCode, oldSeverity, newSeverity);
        }

        await _context.SaveChangesAsync();
        return Result.Success();
    }

    public async Task<Result> OnApplyRequestedAsync(
        int cabinetGroupId,
        string subCode,
        bool success,
        bool isAuto,
        string? spdOrderNo = null,
        string? failureReason = null)
    {
        var item = await _context.MonitoringItems
            .FirstOrDefaultAsync(m => m.CabinetGroupId == cabinetGroupId && m.SubCode == subCode);

        if (item == null)
            return Result.Failure("监控项不存在");

        var autoApplySetting = await _context.SetAutoApplications
            .AsNoTracking()
            .FirstOrDefaultAsync();
        var blockRetriggerUntilReplenished = autoApplySetting?.BlockRetriggerUntilReplenished ?? true;
        var allowWaitingReplenishRetrigger = !blockRetriggerUntilReplenished;

        var isAllowedState = item.LifecycleState == LifecycleState.WarningPendingApply
            || item.LifecycleState == LifecycleState.ApplyFailed
            || (allowWaitingReplenishRetrigger && item.LifecycleState == LifecycleState.WaitingReplenish);

        if (!isAllowedState)
        {
            return Result.Failure($"当前状态 {item.LifecycleState} 不允许申领操作");
        }

        var oldState = item.LifecycleState;
        LifecycleState newState;
        string reason;

        if (success)
        {
            // 成功：→ WaitingReplenish
            newState = LifecycleState.WaitingReplenish;
            reason = allowWaitingReplenishRetrigger && oldState == LifecycleState.WaitingReplenish
                ? (isAuto
                    ? $"自动申领成功（补货前允许重触发），SPD单号: {spdOrderNo}"
                    : $"手动申领成功（补货前允许重触发），SPD单号: {spdOrderNo}")
                : (isAuto ? $"自动申领成功，SPD单号: {spdOrderNo}" : $"手动申领成功，SPD单号: {spdOrderNo}");
        }
        else
        {
            // 失败：→ ApplyFailed
            newState = LifecycleState.ApplyFailed;
            reason = isAuto ? $"自动申领失败: {failureReason}" : $"手动申领失败: {failureReason}";
        }

        item.LifecycleState = newState;
        item.LastStateChangedAt = DateTime.Now;
        item.LastApplyAt = DateTime.Now;
        item.LastApplyType = (byte)(isAuto ? 1 : 0);
        item.UpdatedAt = DateTime.Now;

        // 记录状态日志
        var extraData = new { spdOrderNo, isAuto, failureReason };
        AddStateLog(item.Id, oldState, newState, item.Severity, reason, JsonSerializer.Serialize(extraData));

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "申领事件: CabinetGroupId={CabinetGroupId}, SubCode={SubCode}, {OldState} → {NewState}, Success={Success}, IsAuto={IsAuto}",
            cabinetGroupId, subCode, oldState, newState, success, isAuto);

        return Result.Success();
    }

    public async Task<Result> OnReplenishDetectedAsync(int cabinetGroupId, string subCode, int replenishQuantity)
    {
        var item = await _context.MonitoringItems
            .FirstOrDefaultAsync(m => m.CabinetGroupId == cabinetGroupId && m.SubCode == subCode);

        if (item == null)
            return Result.Failure("监控项不存在");

        // 只有在 WaitingReplenish 状态下才能检测到补货
        if (item.LifecycleState != LifecycleState.WaitingReplenish)
        {
            _logger.LogDebug(
                "非等待补货状态检测到库存增加: CabinetGroupId={CabinetGroupId}, SubCode={SubCode}, State={State}",
                cabinetGroupId, subCode, item.LifecycleState);
            return Result.Success(); // 不是错误，只是不处理
        }

        var oldState = item.LifecycleState;
        var newState = LifecycleState.Replenished;
        var reason = $"检测到补货，数量: {replenishQuantity}";

        item.LifecycleState = newState;
        item.LastStateChangedAt = DateTime.Now;
        item.LastReplenishedAt = DateTime.Now;
        item.UpdatedAt = DateTime.Now;

        // 记录状态日志
        var extraData = new { replenishQuantity };
        AddStateLog(item.Id, oldState, newState, item.Severity, reason, JsonSerializer.Serialize(extraData));

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "补货检测: CabinetGroupId={CabinetGroupId}, SubCode={SubCode}, {OldState} → {NewState}, Quantity={Quantity}",
            cabinetGroupId, subCode, oldState, newState, replenishQuantity);

        return Result.Success();
    }

    public async Task<Result> OnCycleClosedAsync(int cabinetGroupId, string subCode, bool isManual = false)
    {
        var item = await _context.MonitoringItems
            .FirstOrDefaultAsync(m => m.CabinetGroupId == cabinetGroupId && m.SubCode == subCode);

        if (item == null)
            return Result.Failure("监控项不存在");

        // 只有在 Replenished 状态下才能关闭周期
        if (item.LifecycleState != LifecycleState.Replenished)
        {
            return Result.Failure($"当前状态 {item.LifecycleState} 不允许关闭周期");
        }

        var oldState = item.LifecycleState;
        var newState = LifecycleState.Normal;
        var reason = isManual ? "人工关闭补货周期" : "观察期结束，自动关闭补货周期";

        item.LifecycleState = newState;
        item.LastStateChangedAt = DateTime.Now;
        item.UpdatedAt = DateTime.Now;

        // 记录状态日志
        var extraData = new { isManual };
        AddStateLog(item.Id, oldState, newState, item.Severity, reason, JsonSerializer.Serialize(extraData));

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "周期关闭: CabinetGroupId={CabinetGroupId}, SubCode={SubCode}, {OldState} → {NewState}, IsManual={IsManual}",
            cabinetGroupId, subCode, oldState, newState, isManual);

        return Result.Success();
    }

    public async Task<Result> OnRetryApplyAsync(int cabinetGroupId, string subCode)
    {
        var item = await _context.MonitoringItems
            .FirstOrDefaultAsync(m => m.CabinetGroupId == cabinetGroupId && m.SubCode == subCode);

        if (item == null)
            return Result.Failure("监控项不存在");

        // 只有在 ApplyFailed 状态下才能重试
        if (item.LifecycleState != LifecycleState.ApplyFailed)
        {
            return Result.Failure($"当前状态 {item.LifecycleState} 不允许重试申领");
        }

        var oldState = item.LifecycleState;
        var newState = LifecycleState.WarningPendingApply;
        var reason = "重试申领";

        item.LifecycleState = newState;
        item.LastStateChangedAt = DateTime.Now;
        item.UpdatedAt = DateTime.Now;

        // 记录状态日志
        AddStateLog(item.Id, oldState, newState, item.Severity, reason);

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "重试申领: CabinetGroupId={CabinetGroupId}, SubCode={SubCode}, {OldState} → {NewState}",
            cabinetGroupId, subCode, oldState, newState);

        return Result.Success();
    }

    public async Task<IEnumerable<MonitoringStateLog>> GetStateLogsAsync(Guid monitoringItemId, int? limit = null)
    {
        var query = _context.MonitoringStateLogs
            .Where(l => l.MonitoringItemId == monitoringItemId)
            .OrderByDescending(l => l.OccurredAt);

        if (limit.HasValue)
            query = (IOrderedQueryable<MonitoringStateLog>)query.Take(limit.Value);

        return await query.ToListAsync();
    }

    public Severity CalculateSeverity(int currentTotal, int warningLine, int severeShortageLine)
    {
        if (currentTotal <= severeShortageLine)
            return Severity.SevereShortage;
        if (currentTotal <= warningLine)
            return Severity.Warning;
        return Severity.Normal;
    }

    private void AddStateLog(
        Guid monitoringItemId,
        LifecycleState? oldState,
        LifecycleState newState,
        Severity severity,
        string? reason = null,
        string? extraData = null)
    {
        var log = new MonitoringStateLog
        {
            MonitoringItemId = monitoringItemId,
            OldState = oldState,
            NewState = newState,
            Severity = severity,
            OccurredAt = DateTime.Now,
            Reason = reason,
            ExtraData = extraData
        };

        _context.MonitoringStateLogs.Add(log);
    }
}
