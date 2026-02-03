using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Entities.Settings;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Infrastructure.Services;
using LowValueCabinet.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LowValueCabinet.Web.Controllers;

public class MqttSettingsController : Controller
{
    private readonly IMqttSettingsService _mqttSettingsService;
    private readonly AppDbContext _context;
    private readonly ILogger<MqttSettingsController> _logger;

    public MqttSettingsController(
        IMqttSettingsService mqttSettingsService,
        AppDbContext context,
        ILogger<MqttSettingsController> logger)
    {
        _mqttSettingsService = mqttSettingsService;
        _context = context;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        var settings = await _mqttSettingsService.GetSettingsAsync();
        var status = await _mqttSettingsService.GetConnectionStatusAsync();
        var cabinetGroups = await _context.CabinetGroups
            .Where(g => g.IsActive)
            .OrderBy(g => g.Name)
            .Select(g => new CabinetGroupOption { Id = g.Id, Name = g.Name })
            .ToListAsync();

        var detectedIp = _mqttSettingsService.GetLocalIpAddress();
        var localIpv4Options = NodeIdentityHelper.GetLocalIpv4NodeOptions();

        var selectedLocalIp = settings.LocalHostIp ?? detectedIp;
        var selectedNodeId = NodeIdentityHelper.GetNodeIdFromLocalIpv4(selectedLocalIp);

        var centralApiPort = 5001;
        var centralApiHost = settings.CentralHost;
        if (!string.IsNullOrWhiteSpace(settings.RegisterApiUrl)
            && Uri.TryCreate(settings.RegisterApiUrl, UriKind.Absolute, out var registerUri))
        {
            centralApiPort = registerUri.Port;
            centralApiHost = registerUri.Host;
        }

        var viewModel = new MqttSettingsViewModel
        {
            Settings = settings,
            Status = status,
            CabinetGroups = cabinetGroups,
            DetectedLocalIp = detectedIp,
            LocalIpv4Options = localIpv4Options,
            SelectedNodeId = selectedNodeId,
            CentralApiHost = centralApiHost,
            CentralApiPort = centralApiPort
        };

        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCentral(
        bool centralEnabled,
        string? centralHost,
        int centralPort,
        string? centralApiHost,
        int centralApiPort,
        string? centralUsername,
        string? centralPassword,
        string? localHostIp,
        string? localHostName,
        int syncIntervalSeconds,
        int reconnectIntervalSeconds)
    {
        var settings = await _mqttSettingsService.GetSettingsAsync();

        settings.CentralEnabled = centralEnabled;
        settings.CentralHost = centralHost;
        settings.CentralPort = centralPort;
        settings.CentralUsername = centralUsername;
        settings.CentralPassword = centralPassword;
        settings.LocalHostIp = localHostIp;
        settings.LocalHostName = localHostName;

        // 中央路由 HTTP API（与 MQTT 端口分离）
        var apiPort = centralApiPort > 0 ? centralApiPort : 5001;
        var apiHost = !string.IsNullOrWhiteSpace(centralApiHost)
            ? centralApiHost
            : centralHost;

        if (!string.IsNullOrWhiteSpace(apiHost))
        {
            var apiBaseUrl = $"http://{apiHost}:{apiPort}";
            settings.RegisterApiUrl = $"{apiBaseUrl}/api/routes/register";
            settings.SyncApiUrl = $"{apiBaseUrl}/api/routes/sync";
        }
        else
        {
            settings.RegisterApiUrl = null;
            settings.SyncApiUrl = null;
        }

        settings.SyncIntervalSeconds = syncIntervalSeconds > 0 ? syncIntervalSeconds : 60;
        settings.ReconnectIntervalSeconds = reconnectIntervalSeconds > 0 ? reconnectIntervalSeconds : 5;

        var result = await _mqttSettingsService.SaveSettingsAsync(settings);

        if (result.IsSuccess)
        {
            TempData["Success"] = "MQTT 配置已保存，正在重新连接...";
            await _mqttSettingsService.ReconnectAsync();
        }
        else
        {
            TempData["Error"] = $"保存失败: {result.ErrorMessage}";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reconnect()
    {
        var result = await _mqttSettingsService.ReconnectAsync();

        if (result.IsSuccess)
        {
            TempData["Success"] = "重连指令已发送";
        }
        else
        {
            TempData["Error"] = $"重连失败: {result.ErrorMessage}";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> GetStatus()
    {
        var status = await _mqttSettingsService.GetConnectionStatusAsync();
        return Json(status);
    }

    [HttpGet]
    public IActionResult GetLocalIp()
    {
        var ip = _mqttSettingsService.GetLocalIpAddress();
        return Json(new { ip });
    }
}

public class MqttSettingsViewModel
{
    public MqttSettings Settings { get; set; } = new();
    public MqttConnectionStatus Status { get; set; } = new();
    public IEnumerable<CabinetGroupOption> CabinetGroups { get; set; } = new List<CabinetGroupOption>();
    public string? DetectedLocalIp { get; set; }
    public IReadOnlyList<LocalIpv4NodeOption> LocalIpv4Options { get; set; } = new List<LocalIpv4NodeOption>();
    public string? SelectedNodeId { get; set; }
    public string? CentralApiHost { get; set; }
    public int CentralApiPort { get; set; } = 5001;
}
