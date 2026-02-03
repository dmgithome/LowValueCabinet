using System.Text.Json;
using LowValueCabinet.Application.Common;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace LowValueCabinet.Web.Controllers;

/// <summary>
/// 中央路由看板（只读）
/// </summary>
public class CentralRouterController : Controller
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IMqttSettingsService _mqttSettingsService;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly CentralMonitoringOptions _monitoringOptions;

    public CentralRouterController(
        IMqttSettingsService mqttSettingsService,
        IHttpClientFactory httpClientFactory,
        IOptions<CentralMonitoringOptions> monitoringOptions)
    {
        _mqttSettingsService = mqttSettingsService;
        _httpClientFactory = httpClientFactory;
        _monitoringOptions = monitoringOptions.Value;
    }

    public async Task<IActionResult> Index()
    {
        var vm = new CentralRouterDashboardViewModel
        {
            HeartbeatIntervalSeconds = _monitoringOptions.HeartbeatIntervalSeconds,
            // 心跳离线阈值：按用户配置（默认 300s）
            HeartbeatTimeoutSeconds = _monitoringOptions.DeviceOnlineTimeoutSeconds
        };

        var settings = await _mqttSettingsService.GetSettingsAsync();
        if (!settings.CentralEnabled)
        {
            vm.Notice = "当前主机未启用中央路由（不会参与路由/不会上报心跳），但仍可查看中央路由数据。";
        }

        var registerUrl = settings.ComputedRegisterApiUrl;
        if (string.IsNullOrWhiteSpace(registerUrl) || !Uri.TryCreate(registerUrl, UriKind.Absolute, out var registerUri))
        {
            vm.Error = "中央路由 API 未配置：请在「MQTT 配置」中填写“中央路由 API 地址/端口”。";
            return View(vm);
        }

        var apiBase = new Uri(registerUri.GetLeftPart(UriPartial.Authority));
        vm.ApiBaseUrl = apiBase.ToString().TrimEnd('/');

        var cancellationToken = HttpContext.RequestAborted;
        var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(10);

        try
        {
            vm.Hosts = await client.GetFromJsonAsync<List<HostRouteDto>>(
                           new Uri(apiBase, "/api/routes/hosts"),
                           JsonOptions,
                           cancellationToken)
                       ?? new List<HostRouteDto>();

            vm.Cabinets = await client.GetFromJsonAsync<List<CabinetRouteDto>>(
                              new Uri(apiBase, "/api/routes/cabinets"),
                              JsonOptions,
                              cancellationToken)
                          ?? new List<CabinetRouteDto>();

            vm.Sensors = await client.GetFromJsonAsync<List<SensorRouteDto>>(
                             new Uri(apiBase, "/api/routes/sensors"),
                             JsonOptions,
                             cancellationToken)
                         ?? new List<SensorRouteDto>();
        }
        catch (Exception ex)
        {
            vm.Error = $"读取中央路由数据失败：{ex.Message}";
        }

        return View(vm);
    }
}
