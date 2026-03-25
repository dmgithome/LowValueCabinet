using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Monitoring;
using LowValueCabinet.Domain.Entities.Settings;
using LowValueCabinet.Domain.Enums;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Infrastructure.Services;
using LowValueCabinet.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text.Json;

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
        var latestFailureReasonsByItemId = await BuildLatestFailureReasonMapAsync(itemsList);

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
        var goodsMap = await _context.Goods
            .Where(g => subCodes.Contains(g.SubCode))
            .ToDictionaryAsync(g => g.SubCode);

        var monitoringItemMap = itemsList.ToDictionary(
            item => (item.CabinetGroupId, item.SubCode),
            item => item);

        var cabinetGroupNameMap = cabinetGroups.ToDictionary(g => g.Id, g => g.Name);
        var strategyItems = strategies.Select(s =>
        {
            goodsMap.TryGetValue(s.SubCode, out var goods);
            var currentTotal = monitoringItemMap.TryGetValue((s.CabinetGroupId, s.SubCode), out var item)
                ? item.CurrentTotal
                : 0;
            var calculation = ApplyQuantityCalculator.Calculate(s, currentTotal, goods?.SellPkgUnitNum);

            return new MonitoringStrategyRowViewModel
            {
                CabinetGroupId = s.CabinetGroupId,
                CabinetGroupName = cabinetGroupNameMap.TryGetValue(s.CabinetGroupId, out var groupName)
                    ? groupName
                    : $"货架组 {s.CabinetGroupId}",
                SubCode = s.SubCode,
                GoodsName = goods?.Name ?? "-",
                GoodsSpec = goods?.Spec,
                GoodsManufacturer = goods?.Manufacturer,
                GoodsUnit = goods?.Unit,
                SellPkgUnit = goods?.SellPkgUnit,
                SellPkgSpec = goods?.SellPkgSpec,
                SellPkgUnitNum = goods?.SellPkgUnitNum,
                CurrentTotal = currentTotal,
                RawApplyQuantityPreview = calculation.RawQuantity,
                RoundedApplyQuantityPreview = calculation.RoundedQuantity,
                UpdatedAt = s.UpdatedAt,
                Request = new UpdateMonitoringStrategyRequest
                {
                    IsWarningEnabled = s.IsWarningEnabled,
                    IsAutoApplyEnabled = s.IsAutoApplyEnabled,
                    WarningLine = s.WarningLine,
                    SevereShortageLine = s.SevereShortageLine,
                    QuantityMode = s.QuantityMode,
                    FixedApplyQuantity = s.FixedApplyQuantity,
                    TargetStockQuantity = s.TargetStockQuantity
                }
            };
        }).ToList();

        var autoApplySetting = await _context.SetAutoApplications
            .AsNoTracking()
            .FirstOrDefaultAsync() ?? new SetAutoApplication
            {
                GlobalWarningEnabled = true,
                Enabled = false,
                TriggerMode = 0,
                BlockRetriggerUntilReplenished = true,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };

        var viewModel = new MonitoringViewModel
        {
            AllItems = filteredItems.ToList(),
            AlertItems = alertItems.ToList(),
            ApplyOrders = applyOrders,
            ReplenishItems = replenishItems.ToList(),
            CabinetGroups = cabinetGroups,
            StrategyItems = strategyItems,
            AutoApplySetting = new AutoApplySettingsViewModel
            {
                GlobalWarningEnabled = autoApplySetting.GlobalWarningEnabled,
                Enabled = autoApplySetting.Enabled,
                TriggerMode = autoApplySetting.TriggerMode,
                ExecuteTimePoints = autoApplySetting.ExecuteTimePoints,
                ExecuteWeekDays = autoApplySetting.ExecuteWeekDays,
                BlockRetriggerUntilReplenished = autoApplySetting.BlockRetriggerUntilReplenished,
                LastExecuteTime = autoApplySetting.LastExecuteTime,
                UpdatedAt = autoApplySetting.UpdatedAt
            },
            LatestFailureReasonsByItemId = latestFailureReasonsByItemId,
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
        var logs = (await _stateMachineService.GetStateLogsAsync(item.Id, 20)).ToList();

        ViewBag.Strategy = strategy;
        ViewBag.Logs = logs;
        ViewBag.LatestFailureReason = logs
            .Where(log => log.NewState == LifecycleState.ApplyFailed)
            .Select(ExtractFailureReason)
            .FirstOrDefault(reason => !string.IsNullOrWhiteSpace(reason));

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
        var result = await UpdateStrategyInternalAsync(cabinetGroupId, subCode, request);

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
    /// 策略配置实时保存（JSON）
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStrategyRealtime([FromBody] UpdateStrategyRealtimeRequest? request)
    {
        if (request == null || request.Request == null || request.CabinetGroupId <= 0 || string.IsNullOrWhiteSpace(request.SubCode))
        {
            return BadRequest(RealtimeSaveResponse.Fail("参数不完整", new Dictionary<string, string>
            {
                ["SubCode"] = "请提供有效的货柜组与商品编码"
            }));
        }

        var result = await UpdateStrategyInternalAsync(request.CabinetGroupId, request.SubCode, request.Request);
        if (!result.IsSuccess)
        {
            var fieldErrors = MapStrategyErrorToField(result.ErrorMessage);
            return BadRequest(RealtimeSaveResponse.Fail(result.ErrorMessage ?? "监控策略保存失败", fieldErrors));
        }

        var updatedAt = await _context.MonitoringStrategies
            .AsNoTracking()
            .Where(s => s.CabinetGroupId == request.CabinetGroupId && s.SubCode == request.SubCode)
            .Select(s => (DateTime?)s.UpdatedAt)
            .FirstOrDefaultAsync();

        return Ok(RealtimeSaveResponse.Ok("监控策略已更新", updatedAt));
    }

    /// <summary>
    /// 自动申领全局设置实时保存（JSON）
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateAutoApplyRealtime([FromBody] UpdateAutoApplySettingsRequest? request)
    {
        if (request == null)
        {
            return BadRequest(RealtimeSaveResponse.Fail("请求体不能为空"));
        }

        var fieldErrors = ValidateAutoApplyRequest(request);
        if (fieldErrors.Count > 0)
        {
            return BadRequest(RealtimeSaveResponse.Fail("参数校验失败", fieldErrors));
        }

        var setting = await _context.SetAutoApplications.FirstOrDefaultAsync();
        if (setting == null)
        {
            setting = new SetAutoApplication();
            _context.SetAutoApplications.Add(setting);
        }

        setting.GlobalWarningEnabled = request.GlobalWarningEnabled;
        setting.Enabled = request.Enabled;
        setting.TriggerMode = request.TriggerMode;
        setting.ExecuteTimePoints = NormalizeOptionalText(request.ExecuteTimePoints);
        setting.ExecuteWeekDays = NormalizeOptionalText(request.ExecuteWeekDays);
        setting.BlockRetriggerUntilReplenished = request.BlockRetriggerUntilReplenished;
        setting.UpdatedAt = DateTime.Now;

        await _context.SaveChangesAsync();

        return Ok(RealtimeSaveResponse.Ok("自动申领设置已更新", setting.UpdatedAt));
    }

    /// <summary>
    /// 手动申领
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ManualApply(int cabinetGroupId, string subCode)
    {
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

        var monitoringItem = await _monitoringPoolService.GetMonitoringItemAsync(cabinetGroupId, subCode);
        var currentTotal = monitoringItem?.CurrentTotal ?? 0;
        var goods = await _context.Goods
            .AsNoTracking()
            .FirstOrDefaultAsync(g => g.SubCode == subCode);
        var calculation = ApplyQuantityCalculator.Calculate(strategy, currentTotal, goods?.SellPkgUnitNum);

        if (!calculation.IsConfigured)
        {
            TempData["Error"] = BuildApplyQuantityNotConfiguredMessage(subCode);
            return RedirectToAction(nameof(Index), new
            {
                activeTab = "strategy",
                strategyCabinetGroupId = cabinetGroupId
            });
        }

        if (calculation.RoundedQuantity <= 0)
        {
            TempData["Error"] = $"商品 {subCode} 当前库存已满足目标，当前无需申领。";
            return RedirectToAction(nameof(Index), new
            {
                activeTab = "strategy",
                strategyCabinetGroupId = cabinetGroupId
            });
        }

        var quantity = calculation.RoundedQuantity;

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

    private async Task<Result> UpdateStrategyInternalAsync(
        int cabinetGroupId,
        string subCode,
        UpdateMonitoringStrategyRequest request)
    {
        if (request == null)
        {
            return Result.Failure("请求参数不能为空");
        }

        return await _monitoringPoolService.UpdateStrategyAsync(cabinetGroupId, subCode, request);
    }

    private static IReadOnlyDictionary<string, string> MapStrategyErrorToField(string? errorMessage)
    {
        if (string.IsNullOrWhiteSpace(errorMessage))
        {
            return new Dictionary<string, string>();
        }

        var fieldErrors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (errorMessage.Contains("严重缺货线", StringComparison.Ordinal))
        {
            fieldErrors["SevereShortageLine"] = errorMessage;
        }
        else if (errorMessage.Contains("预警线", StringComparison.Ordinal))
        {
            fieldErrors["WarningLine"] = errorMessage;
        }
        else if (errorMessage.Contains("补货模式", StringComparison.Ordinal))
        {
            fieldErrors["QuantityMode"] = errorMessage;
        }
        else if (errorMessage.Contains("固定申领数量", StringComparison.Ordinal))
        {
            fieldErrors["FixedApplyQuantity"] = errorMessage;
        }
        else if (errorMessage.Contains("目标库存", StringComparison.Ordinal))
        {
            fieldErrors["TargetStockQuantity"] = errorMessage;
        }

        return fieldErrors;
    }

    private static Dictionary<string, string> ValidateAutoApplyRequest(UpdateAutoApplySettingsRequest request)
    {
        var fieldErrors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (request.TriggerMode is < 0 or > 2)
        {
            fieldErrors["TriggerMode"] = "触发模式无效";
        }

        if (fieldErrors.Count > 0)
        {
            return fieldErrors;
        }

        if (!request.Enabled)
        {
            return fieldErrors;
        }

        if (!TryNormalizeWeekDays(request.ExecuteWeekDays, out var normalizedWeekDays, out var weekDayError))
        {
            fieldErrors["ExecuteWeekDays"] = weekDayError;
        }
        else
        {
            request.ExecuteWeekDays = normalizedWeekDays;
        }

        if (!TryNormalizeTimePoints(request.ExecuteTimePoints, out var normalizedTimePoints, out var timePointError))
        {
            fieldErrors["ExecuteTimePoints"] = timePointError;
        }
        else
        {
            request.ExecuteTimePoints = normalizedTimePoints;
        }

        return fieldErrors;
    }

    private static bool TryNormalizeTimePoints(string? rawValue, out string normalized, out string errorMessage)
    {
        normalized = string.Empty;
        errorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(rawValue))
        {
            errorMessage = "请至少配置一个执行时间点（格式 HH:mm）";
            return false;
        }

        var normalizedPoints = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var segment in rawValue.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!TimeSpan.TryParseExact(segment, @"hh\:mm", CultureInfo.InvariantCulture, out var time))
            {
                errorMessage = $"无效时间点: {segment}，请使用 HH:mm 格式";
                return false;
            }

            var point = time.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            if (seen.Add(point))
            {
                normalizedPoints.Add(point);
            }
        }

        if (normalizedPoints.Count == 0)
        {
            errorMessage = "请至少配置一个执行时间点（格式 HH:mm）";
            return false;
        }

        normalized = string.Join(",", normalizedPoints);
        return true;
    }

    private static bool TryNormalizeWeekDays(string? rawValue, out string normalized, out string errorMessage)
    {
        normalized = string.Empty;
        errorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(rawValue))
        {
            errorMessage = "请配置执行星期（1=周一，7=周日）";
            return false;
        }

        var weekDays = new SortedSet<int>();
        foreach (var segment in rawValue.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!int.TryParse(segment, out var day) || day < 1 || day > 7)
            {
                errorMessage = $"无效星期配置: {segment}，允许范围为 1 到 7";
                return false;
            }

            weekDays.Add(day);
        }

        if (weekDays.Count == 0)
        {
            errorMessage = "请至少配置一个执行星期（1=周一，7=周日）";
            return false;
        }

        normalized = string.Join(",", weekDays);
        return true;
    }

    private static string? NormalizeOptionalText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim();
    }

    private async Task<Dictionary<Guid, string>> BuildLatestFailureReasonMapAsync(
        IEnumerable<MonitoringItem> monitoringItems)
    {
        var failedItemIds = monitoringItems
            .Where(item => item.LifecycleState == LifecycleState.ApplyFailed)
            .Select(item => item.Id)
            .Distinct()
            .ToList();

        if (failedItemIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        var failureLogs = await _context.MonitoringStateLogs
            .AsNoTracking()
            .Where(log => failedItemIds.Contains(log.MonitoringItemId)
                && log.NewState == LifecycleState.ApplyFailed)
            .OrderByDescending(log => log.OccurredAt)
            .ToListAsync();

        return failureLogs
            .GroupBy(log => log.MonitoringItemId)
            .Select(group => new
            {
                MonitoringItemId = group.Key,
                FailureReason = ExtractFailureReason(group.First())
            })
            .Where(item => !string.IsNullOrWhiteSpace(item.FailureReason))
            .ToDictionary(item => item.MonitoringItemId, item => item.FailureReason!);
    }

    private static string? ExtractFailureReason(MonitoringStateLog log)
    {
        var reasonFromExtraData = TryGetFailureReasonFromExtraData(log.ExtraData);
        if (!string.IsNullOrWhiteSpace(reasonFromExtraData))
        {
            return reasonFromExtraData;
        }

        if (string.IsNullOrWhiteSpace(log.Reason))
        {
            return null;
        }

        const string autoPrefix = "自动申领失败:";
        const string manualPrefix = "手动申领失败:";

        if (log.Reason.StartsWith(autoPrefix, StringComparison.Ordinal)
            || log.Reason.StartsWith(manualPrefix, StringComparison.Ordinal))
        {
            var separatorIndex = log.Reason.IndexOf(':');
            if (separatorIndex >= 0 && separatorIndex < log.Reason.Length - 1)
            {
                var detail = log.Reason[(separatorIndex + 1)..].Trim();
                if (!string.IsNullOrWhiteSpace(detail))
                {
                    return detail;
                }
            }
        }

        return log.Reason.Trim();
    }

    private static string? TryGetFailureReasonFromExtraData(string? extraData)
    {
        if (string.IsNullOrWhiteSpace(extraData))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(extraData);
            if (!document.RootElement.TryGetProperty("failureReason", out var failureReasonElement))
            {
                return null;
            }

            var failureReason = failureReasonElement.GetString();
            return string.IsNullOrWhiteSpace(failureReason)
                ? null
                : failureReason.Trim();
        }
        catch (JsonException)
        {
            return null;
        }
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
