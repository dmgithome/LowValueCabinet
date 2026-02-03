using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Enums;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LowValueCabinet.Web.Controllers;

/// <summary>
/// 监控中心控制器
/// </summary>
public class MonitoringController : Controller
{
    private readonly IMonitoringPoolService _monitoringPoolService;
    private readonly IMonitoringStateMachineService _stateMachineService;
    private readonly ICabinetService _cabinetService;
    private readonly IApplyService _applyService;
    private readonly AppDbContext _context;

    public MonitoringController(
        IMonitoringPoolService monitoringPoolService,
        IMonitoringStateMachineService stateMachineService,
        ICabinetService cabinetService,
        IApplyService applyService,
        AppDbContext context)
    {
        _monitoringPoolService = monitoringPoolService;
        _stateMachineService = stateMachineService;
        _cabinetService = cabinetService;
        _applyService = applyService;
        _context = context;
    }

    /// <summary>
    /// 监控中心首页（5 Tabs）
    /// </summary>
    public async Task<IActionResult> Index(int? cabinetGroupId, LifecycleState? state, Severity? severity)
    {
        // 获取所有监控项
        var allItems = await _monitoringPoolService.GetActiveMonitoringItemsAsync();
        var itemsList = allItems.ToList();

        // 筛选
        var filteredItems = itemsList.AsEnumerable();
        if (cabinetGroupId.HasValue)
            filteredItems = filteredItems.Where(i => i.CabinetGroupId == cabinetGroupId.Value);
        if (state.HasValue)
            filteredItems = filteredItems.Where(i => i.LifecycleState == state.Value);
        if (severity.HasValue)
            filteredItems = filteredItems.Where(i => i.Severity == severity.Value);

        // 获取预警和缺货项
        var alertItems = itemsList.Where(i =>
            i.Severity != Severity.Normal ||
            i.LifecycleState == LifecycleState.WarningPendingApply ||
            i.LifecycleState == LifecycleState.ApplyFailed);

        // 获取补货跟踪项
        var replenishItems = itemsList.Where(i =>
            i.LifecycleState == LifecycleState.WaitingReplenish ||
            i.LifecycleState == LifecycleState.Replenished);

        // 获取最近的申领单
        var applyOrders = await _context.ApplyOrders
            .Include(o => o.Items)
            .OrderByDescending(o => o.CreatedAt)
            .Take(50)
            .ToListAsync();

        // 获取所有策略
        var strategies = await _context.MonitoringStrategies
            .OrderBy(s => s.CabinetGroupId)
            .ThenBy(s => s.SubCode)
            .ToListAsync();

        // 获取货架组列表
        var cabinetGroups = await _context.CabinetGroups
            .Where(g => g.IsActive)
            .Select(g => new CabinetGroupOption { Id = g.Id, Name = g.Name })
            .ToListAsync();

        var viewModel = new MonitoringViewModel
        {
            AllItems = filteredItems.ToList(),
            AlertItems = alertItems.ToList(),
            ApplyOrders = applyOrders,
            ReplenishItems = replenishItems.ToList(),
            Strategies = strategies,
            CabinetGroups = cabinetGroups
        };

        return View(viewModel);
    }

    /// <summary>
    /// 监控项详情
    /// </summary>
    public async Task<IActionResult> Details(int cabinetGroupId, string subCode)
    {
        var item = await _monitoringPoolService.GetMonitoringItemAsync(cabinetGroupId, subCode);
        if (item == null)
            return NotFound();

        var strategy = await _monitoringPoolService.GetStrategyAsync(cabinetGroupId, subCode);
        var logs = await _stateMachineService.GetStateLogsAsync(item.Id, 20);

        ViewBag.Strategy = strategy;
        ViewBag.Logs = logs;

        return View(item);
    }

    /// <summary>
    /// 编辑监控策略
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> EditStrategy(int cabinetGroupId, string subCode)
    {
        var strategy = await _monitoringPoolService.GetStrategyAsync(cabinetGroupId, subCode);
        if (strategy == null)
            return NotFound();

        return View(strategy);
    }

    /// <summary>
    /// 保存监控策略
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditStrategy(int cabinetGroupId, string subCode, int warningLine, int severeShortageLine)
    {
        var result = await _monitoringPoolService.UpdateStrategyAsync(cabinetGroupId, subCode, warningLine, severeShortageLine);

        if (!result.IsSuccess)
        {
            TempData["Error"] = result.ErrorMessage;
            return RedirectToAction(nameof(Details), new { cabinetGroupId, subCode });
        }

        TempData["Success"] = "监控策略已更新";
        return RedirectToAction(nameof(Details), new { cabinetGroupId, subCode });
    }

    /// <summary>
    /// 手动申领
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ManualApply(int cabinetGroupId, string subCode)
    {
        // 获取策略中的申领数量
        var strategy = await _monitoringPoolService.GetStrategyAsync(cabinetGroupId, subCode);
        var quantity = strategy?.DefaultNeedNumber ?? 10;

        var result = await _applyService.ManualApplyAsync(cabinetGroupId, subCode, quantity, User.Identity?.Name);

        if (!result.IsSuccess)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = $"申领单 {result.Data?.Code} 已创建";
        }

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// 重试申领
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RetryApply(int cabinetGroupId, string subCode)
    {
        var result = await _stateMachineService.OnRetryApplyAsync(cabinetGroupId, subCode);

        if (!result.IsSuccess)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = "已重置为待申领状态";
        }

        return RedirectToAction(nameof(Details), new { cabinetGroupId, subCode });
    }

    /// <summary>
    /// 关闭补货周期
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CloseCycle(int cabinetGroupId, string subCode)
    {
        var result = await _stateMachineService.OnCycleClosedAsync(cabinetGroupId, subCode, isManual: true);

        if (!result.IsSuccess)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = "补货周期已关闭";
        }

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// 批量更新策略
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BatchUpdateStrategy(
        int cabinetGroupId,
        int? warningLine,
        int? severeShortageLine,
        bool? autoApplyEnabled,
        int? applyQuantity)
    {
        var strategies = await _context.MonitoringStrategies
            .Where(s => s.CabinetGroupId == cabinetGroupId)
            .ToListAsync();

        foreach (var strategy in strategies)
        {
            if (warningLine.HasValue)
                strategy.WarningLine = warningLine.Value;
            if (severeShortageLine.HasValue)
                strategy.SevereShortageLine = severeShortageLine.Value;
            if (autoApplyEnabled.HasValue)
                strategy.IsAutoApplyEnabled = autoApplyEnabled.Value;
            if (applyQuantity.HasValue)
                strategy.DefaultNeedNumber = applyQuantity.Value;

            strategy.UpdatedAt = DateTime.Now;
        }

        await _context.SaveChangesAsync();

        TempData["Success"] = $"已更新 {strategies.Count} 条策略";
        return RedirectToAction(nameof(Index));
    }
}
