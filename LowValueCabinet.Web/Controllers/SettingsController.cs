using LowValueCabinet.Application.Common;
using LowValueCabinet.Domain.Entities.Integration;
using LowValueCabinet.Domain.Entities.Settings;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LowValueCabinet.Web.Controllers;

/// <summary>
/// 配置中心控制器
/// </summary>
public class SettingsController : Controller
{
    private readonly AppDbContext _context;
    private readonly DatabaseInitializer _dbInitializer;

    public SettingsController(AppDbContext context, DatabaseInitializer dbInitializer)
    {
        _context = context;
        _dbInitializer = dbInitializer;
    }

    /// <summary>
    /// 配置中心首页
    /// </summary>
    public async Task<IActionResult> Index()
    {
        var systemConfigs = await _context.SystemConfigs
            .OrderBy(c => c.Key)
            .ToListAsync();
        var debugPanelConfig = systemConfigs.FirstOrDefault(c => c.Key == SystemConfigKeys.UiDebugPanelEnabled);

        var viewModel = new SettingsViewModel
        {
            Endpoints = await _context.IntegrationEndpoints.ToListAsync(),
            BackLightSetting = await _context.SetBackLights.FirstOrDefaultAsync() ?? new SetBackLight(),
            SpdSyncSetting = await _context.SetSpdSyncTimeIntervals.FirstOrDefaultAsync() ?? new SetSPDSyncTimeInterval(),
            AutoApplySetting = await _context.SetAutoApplications.FirstOrDefaultAsync() ?? new SetAutoApplication(),
            SystemConfigs = systemConfigs,
            UiDebugPanelEnabled = debugPanelConfig?.BoolValue ?? false,
            UiDebugPanelUpdatedAt = debugPanelConfig?.UpdatedAt
        };

        return View(viewModel);
    }

    #region SPD 端点配置

    /// <summary>
    /// 保存 SPD 端点配置
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveEndpoint(int id, string name, string url, string? type, bool isEnabled, string? description)
    {
        var endpoint = await _context.IntegrationEndpoints.FindAsync(id);
        if (endpoint == null)
        {
            endpoint = new IntegrationEndpoint();
            _context.IntegrationEndpoints.Add(endpoint);
        }

        endpoint.Name = name;
        endpoint.Url = url;
        endpoint.Type = type;
        endpoint.IsEnabled = isEnabled;
        endpoint.Description = description;
        endpoint.UpdatedAt = DateTime.Now;

        await _context.SaveChangesAsync();
        TempData["Success"] = "端点配置已保存";

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// 添加新端点
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddEndpoint(string name, string url, string? type, string? description)
    {
        var endpoint = new IntegrationEndpoint
        {
            Name = name,
            Url = url,
            Type = type,
            Description = description,
            IsEnabled = true
        };

        _context.IntegrationEndpoints.Add(endpoint);
        await _context.SaveChangesAsync();

        TempData["Success"] = "端点已添加";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// 删除端点
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteEndpoint(int id)
    {
        var endpoint = await _context.IntegrationEndpoints.FindAsync(id);
        if (endpoint != null)
        {
            _context.IntegrationEndpoints.Remove(endpoint);
            await _context.SaveChangesAsync();
            TempData["Success"] = "端点已删除";
        }

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// 批量更新 SPD BaseUrl
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateSpdBaseUrl(string baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            TempData["Error"] = "BaseUrl 不能为空";
            return RedirectToAction(nameof(Index));
        }

        await _dbInitializer.UpdateSpdBaseUrlAsync(baseUrl);
        TempData["Success"] = $"已批量更新 SPD 端点地址为 {baseUrl}";

        return RedirectToAction(nameof(Index));
    }

    #endregion

    #region 背光设置

    /// <summary>
    /// 保存背光设置
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveBackLight(bool isStartUp, string? startTime, string? endTime)
    {
        var setting = await _context.SetBackLights.FirstOrDefaultAsync();
        if (setting == null)
        {
            setting = new SetBackLight();
            _context.SetBackLights.Add(setting);
        }

        setting.IsStartUp = isStartUp;
        setting.StartTime = startTime;
        setting.EndTime = endTime;
        setting.UpdatedAt = DateTime.Now;

        await _context.SaveChangesAsync();
        TempData["Success"] = "背光设置已保存";

        return RedirectToAction(nameof(Index));
    }

    #endregion

    #region SPD 同步设置

    /// <summary>
    /// 保存 SPD 同步设置
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSpdSync(bool enabled, int intervalMinutes)
    {
        var setting = await _context.SetSpdSyncTimeIntervals.FirstOrDefaultAsync();
        if (setting == null)
        {
            setting = new SetSPDSyncTimeInterval();
            _context.SetSpdSyncTimeIntervals.Add(setting);
        }

        setting.Enabled = enabled;
        setting.IntervalMinutes = intervalMinutes;
        setting.UpdatedAt = DateTime.Now;

        await _context.SaveChangesAsync();
        TempData["Success"] = "SPD 同步设置已保存";

        return RedirectToAction(nameof(Index));
    }

    #endregion

    #region 自动申领设置

    /// <summary>
    /// 保存自动申领设置
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAutoApply(
        bool enabled,
        int triggerMode,
        string? executeTimePoints,
        string? executeWeekDays,
        bool globalWarningEnabled = true,
        bool blockRetriggerUntilReplenished = true,
        int timeMode = 0,
        int intervalMinutes = 30)
    {
        var setting = await _context.SetAutoApplications.FirstOrDefaultAsync();
        if (setting == null)
        {
            setting = new SetAutoApplication();
            _context.SetAutoApplications.Add(setting);
        }

        setting.GlobalWarningEnabled = globalWarningEnabled;
        setting.Enabled = enabled;
        setting.TriggerMode = triggerMode;
        setting.TimeMode = timeMode;
        setting.IntervalMinutes = intervalMinutes;
        setting.ExecuteTimePoints = executeTimePoints;
        setting.ExecuteWeekDays = executeWeekDays;
        setting.BlockRetriggerUntilReplenished = blockRetriggerUntilReplenished;
        setting.UpdatedAt = DateTime.Now;

        await _context.SaveChangesAsync();
        TempData["Success"] = "自动申领设置已保存。请在监控中心-策略配置中继续维护。";

        return RedirectToAction("Index", "Monitoring", new { activeTab = "strategy" });
    }

    #endregion

    #region 系统配置

    /// <summary>
    /// 保存系统配置
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSystemConfig(string key, string? stringValue, decimal? numberValue, bool? boolValue, string? description)
    {
        var config = await _context.SystemConfigs.FirstOrDefaultAsync(c => c.Key == key);
        if (config == null)
        {
            config = new SystemConfig { Key = key };
            _context.SystemConfigs.Add(config);
        }

        config.StringValue = stringValue;
        config.NumberValue = numberValue;
        config.BoolValue = boolValue;
        config.Description = description;
        config.UpdatedAt = DateTime.Now;

        await _context.SaveChangesAsync();
        TempData["Success"] = $"配置 {key} 已保存";

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// 保存前端调试窗口开关。
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveDebugPanel()
    {
        var enabled = Request.Form["enabled"]
            .Any(v => string.Equals(v, "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(v, "on", StringComparison.OrdinalIgnoreCase)
                || string.Equals(v, "1", StringComparison.OrdinalIgnoreCase));

        await UpsertDebugPanelConfigAsync(enabled);
        TempData["Success"] = enabled
            ? "已开启请求调试窗口（全局生效）"
            : "已关闭请求调试窗口（全局禁用）";

        return Redirect($"{Url.Action(nameof(Index))}#system");
    }

    /// <summary>
    /// 保存前端调试窗口开关（Ajax）。
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveDebugPanelAjax(bool enabled)
    {
        var config = await UpsertDebugPanelConfigAsync(enabled);
        var message = enabled
            ? "已开启请求调试窗口（全局生效）"
            : "已关闭请求调试窗口（全局禁用）";

        return Json(new
        {
            success = true,
            enabled,
            updatedAt = config.UpdatedAt.ToString("yyyy-MM-dd HH:mm"),
            message
        });
    }

    private async Task<SystemConfig> UpsertDebugPanelConfigAsync(bool enabled)
    {
        var config = await _context.SystemConfigs
            .FirstOrDefaultAsync(c => c.Key == SystemConfigKeys.UiDebugPanelEnabled);

        if (config == null)
        {
            config = new SystemConfig { Key = SystemConfigKeys.UiDebugPanelEnabled };
            _context.SystemConfigs.Add(config);
        }

        config.BoolValue = enabled;
        config.StringValue = null;
        config.NumberValue = null;
        config.Description = "是否开启前端请求调试窗口（全局开关）";
        config.UpdatedAt = DateTime.Now;

        await _context.SaveChangesAsync();
        return config;
    }

    #endregion
}

/// <summary>
/// 配置中心视图模型
/// </summary>
public class SettingsViewModel
{
    public List<IntegrationEndpoint> Endpoints { get; set; } = new();
    public SetBackLight BackLightSetting { get; set; } = new();
    public SetSPDSyncTimeInterval SpdSyncSetting { get; set; } = new();
    public SetAutoApplication AutoApplySetting { get; set; } = new();
    public List<SystemConfig> SystemConfigs { get; set; } = new();
    public bool UiDebugPanelEnabled { get; set; }
    public DateTime? UiDebugPanelUpdatedAt { get; set; }
}
