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
        client.Timeout = TimeSpan.FromSeconds(6);

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linkedCts.CancelAfter(TimeSpan.FromSeconds(3));
        var queryToken = linkedCts.Token;

        var hostsTask = QueryRouteAsync<HostRouteDto>(client, apiBase, "/api/routes/hosts", "主机", queryToken);
        var cabinetsTask = QueryRouteAsync<CabinetRouteDto>(client, apiBase, "/api/routes/cabinets", "货柜", queryToken);
        var sensorsTask = QueryRouteAsync<SensorRouteDto>(client, apiBase, "/api/routes/sensors", "货位", queryToken);

        await Task.WhenAll(hostsTask, cabinetsTask, sensorsTask);

        var hostsResult = await hostsTask;
        var cabinetsResult = await cabinetsTask;
        var sensorsResult = await sensorsTask;

        vm.Hosts = hostsResult.Data;
        vm.Cabinets = cabinetsResult.Data;
        vm.Sensors = sensorsResult.Data;

        var warnings = new List<string>();
        if (!string.IsNullOrWhiteSpace(hostsResult.Error))
            warnings.Add(hostsResult.Error);
        if (!string.IsNullOrWhiteSpace(cabinetsResult.Error))
            warnings.Add(cabinetsResult.Error);
        if (!string.IsNullOrWhiteSpace(sensorsResult.Error))
            warnings.Add(sensorsResult.Error);

        if (warnings.Count > 0)
        {
            var warningText = $"部分数据加载失败：{string.Join("；", warnings)}";
            vm.Notice = string.IsNullOrWhiteSpace(vm.Notice)
                ? warningText
                : $"{vm.Notice} {warningText}";
        }

        return View(vm);
    }

    private static async Task<(List<T> Data, string? Error)> QueryRouteAsync<T>(
        HttpClient client,
        Uri apiBase,
        string path,
        string displayName,
        CancellationToken cancellationToken)
    {
        try
        {
            var data = await client.GetFromJsonAsync<List<T>>(
                           new Uri(apiBase, path),
                           JsonOptions,
                           cancellationToken)
                       ?? new List<T>();

            return (data, null);
        }
        catch (OperationCanceledException)
        {
            return (new List<T>(), $"{displayName}接口超时");
        }
        catch (Exception ex)
        {
            return (new List<T>(), $"{displayName}接口异常：{ex.Message}");
        }
    }
}
