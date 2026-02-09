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
    private readonly IApplyService _applyService;
    private readonly AppDbContext _context;

    public MonitoringController(
        IMonitoringPoolService monitoringPoolService,
        IMonitoringStateMachineService stateMachineService,
        IApplyService applyService,
        AppDbContext context)
    {
        _monitoringPoolService = monitoringPoolService;
        _stateMachineService = stateMachineService;
        _applyService = applyService;
        _context = context;
    }

    /// <summary>
    /// 监控中心首页（5 Tabs）
    /// </summary>
    public async Task<IActionResult> Index(
        int? cabinetGroupId,
        LifecycleState? state,
        Severity? severity,
        int? strategyCabinetGroupId,
        string? activeTab)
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

        // 获取货架组列表
        var cabinetGroups = await _context.CabinetGroups
            .Where(g => g.IsActive)
            .Select(g => new CabinetGroupOption { Id = g.Id, Name = g.Name })
            .ToListAsync();

        // 获取策略配置（支持按货架组筛选）
        var strategyQuery = _context.MonitoringStrategies.AsNoTracking();
        if (strategyCabinetGroupId.HasValue)
        {
            strategyQuery = strategyQuery.Where(s => s.CabinetGroupId == strategyCabinetGroupId.Value);
        }

        var strategies = await strategyQuery
            .OrderBy(s => s.CabinetGroupId)
            .ThenBy(s => s.SubCode)
            .ToListAsync();

        var subCodes = strategies.Select(s => s.SubCode).Distinct().ToList();
        var goodsNameMap = await _context.Goods
            .Where(g => subCodes.Contains(g.SubCode))
            .Select(g => new { g.SubCode, g.Name })
            .ToDictionaryAsync(g => g.SubCode, g => g.Name);

        var cabinetGroupNameMap = cabinetGroups.ToDictionary(g => g.Id, g => g.Name);
        var strategyItems = strategies.Select(s => new MonitoringStrategyRowViewModel
        {
            CabinetGroupId = s.CabinetGroupId,
            CabinetGroupName = cabinetGroupNameMap.TryGetValue(s.CabinetGroupId, out var groupName)
                ? groupName
                : $"货架组 {s.CabinetGroupId}",
            SubCode = s.SubCode,
            GoodsName = goodsNameMap.GetValueOrDefault(s.SubCode, "-"),
            UpdatedAt = s.UpdatedAt,
            Request = new UpdateMonitoringStrategyRequest
            {
                IsWarningEnabled = s.IsWarningEnabled,
                IsAutoApplyEnabled = s.IsAutoApplyEnabled,
                WarningLine = s.WarningLine,
                SevereShortageLine = s.SevereShortageLine,
                AutoApplyCooldownMinutes = s.AutoApplyCooldownMinutes,
                DefaultNeedNumber = s.DefaultNeedNumber,
                QuantityMode = s.QuantityMode
            }
        }).ToList();

        var viewModel = new MonitoringViewModel
        {
            AllItems = filteredItems.ToList(),
            AlertItems = alertItems.ToList(),
            ApplyOrders = applyOrders,
            ReplenishItems = replenishItems.ToList(),
            CabinetGroups = cabinetGroups,
            StrategyItems = strategyItems,
            StrategyCabinetGroupId = strategyCabinetGroupId,
            ActiveTab = NormalizeTab(activeTab)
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
    /// 行内保存监控策略
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStrategyInline(
        int cabinetGroupId,
        string subCode,
        UpdateMonitoringStrategyRequest request,
        int? strategyCabinetGroupId)
    {
        var result = await _monitoringPoolService.UpdateStrategyAsync(cabinetGroupId, subCode, request);

        if (!result.IsSuccess)
        {
            TempData["Error"] = result.ErrorMessage;
            return RedirectToAction(nameof(Index), new
            {
                activeTab = "strategy",
                strategyCabinetGroupId = strategyCabinetGroupId ?? cabinetGroupId
            });
        }

        TempData["Success"] = "监控策略已更新";
        return RedirectToAction(nameof(Index), new
        {
            activeTab = "strategy",
            strategyCabinetGroupId = strategyCabinetGroupId ?? cabinetGroupId
        });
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
        if (strategy == null)
        {
            TempData["Error"] = "监控策略不存在";
            return RedirectToAction(nameof(Index), new
            {
                activeTab = "strategy",
                strategyCabinetGroupId = cabinetGroupId
            });
        }

        if (strategy.DefaultNeedNumber <= 0)
        {
            TempData["Error"] = BuildApplyQuantityNotConfiguredMessage(subCode);
            return RedirectToAction(nameof(Index), new
            {
                activeTab = "strategy",
                strategyCabinetGroupId = cabinetGroupId
            });
        }

        var quantity = strategy.DefaultNeedNumber;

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

    private static string NormalizeTab(string? activeTab)
    {
        return activeTab?.ToLowerInvariant() switch
        {
            "overview" => "overview",
            "alerts" => "alerts",
            "apply" => "apply",
            "replenish" => "replenish",
            "strategy" => "strategy",
            _ => "overview"
        };
    }

    private static string BuildApplyQuantityNotConfiguredMessage(string subCode)
    {
        return $"商品 {subCode} 的申领数量未配置，请先在监控中心-策略配置中维护申领数量";
    }
}
