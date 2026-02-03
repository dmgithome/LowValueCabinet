using System.Collections.Concurrent;
using System.Net.Http.Json;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Entities.Settings;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LowValueCabinet.Infrastructure.Services;

public class RouteCacheService : IRouteCacheService
{
    private readonly ILogger<RouteCacheService> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly HttpClient _httpClient;

    private readonly ConcurrentDictionary<string, string> _sensorActualHosts = new();
    private readonly ConcurrentDictionary<string, string> _cabinetActualHosts = new();

    public RouteCacheService(
        ILogger<RouteCacheService> logger,
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpClientFactory)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
        _httpClient = httpClientFactory.CreateClient();
    }

    public Task<string?> GetSensorActualHostAsync(string sensorId)
    {
        _sensorActualHosts.TryGetValue(sensorId, out var host);
        return Task.FromResult(host);
    }

    public Task<string?> GetCabinetActualHostAsync(string cabinetMac)
    {
        _cabinetActualHosts.TryGetValue(cabinetMac, out var host);
        return Task.FromResult(host);
    }

    public void UpdateSensorActualHost(string sensorId, string actualHostIp)
    {
        _sensorActualHosts[sensorId] = actualHostIp;
    }

    public void UpdateCabinetActualHost(string cabinetMac, string actualHostIp)
    {
        _cabinetActualHosts[cabinetMac] = actualHostIp;
    }

    public async Task RefreshCacheAsync(CancellationToken cancellationToken = default)
    {
        var settings = await GetSettingsAsync();

        if (!settings.CentralEnabled || string.IsNullOrEmpty(settings.ComputedSyncApiUrl))
            return;

        var nodeId = NodeIdentityHelper.GetNodeIdFromLocalIpv4(settings.LocalHostIp);
        if (string.IsNullOrWhiteSpace(nodeId))
            return;

        try
        {
            // 参数名沿用 hostIp（历史原因），实际承载的是 nodeId（网口 MAC）
            var url = $"{settings.ComputedSyncApiUrl}?hostIp={Uri.EscapeDataString(nodeId)}";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);

            var httpResponse = await _httpClient.SendAsync(request, cancellationToken);
            httpResponse.EnsureSuccessStatusCode();

            var response = await httpResponse.Content.ReadFromJsonAsync<SyncResponse>(cancellationToken: cancellationToken);

            if (response == null)
                return;

            foreach (var sensor in response.Sensors)
            {
                if (!string.IsNullOrEmpty(sensor.ActualHostIp))
                {
                    _sensorActualHosts[sensor.SensorId] = sensor.ActualHostIp;
                }
            }

            foreach (var cabinet in response.Cabinets)
            {
                if (!string.IsNullOrEmpty(cabinet.ActualHostIp))
                {
                    _cabinetActualHosts[cabinet.CabinetMac] = cabinet.ActualHostIp;
                }
            }

            _logger.LogDebug("路由缓存已刷新: {Sensors} sensors, {Cabinets} cabinets",
                response.Sensors.Count, response.Cabinets.Count);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "刷新路由缓存失败");
        }
    }

    private async Task<MqttSettings> GetSettingsAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.MqttSettings.FirstOrDefaultAsync() ?? new MqttSettings();
    }

    private class SyncResponse
    {
        public List<SensorRouteDto> Sensors { get; set; } = new();
        public List<CabinetRouteDto> Cabinets { get; set; } = new();
    }

    private class SensorRouteDto
    {
        public string SensorId { get; set; } = string.Empty;
        public string OwnerHostIp { get; set; } = string.Empty;
        public string? ActualHostIp { get; set; }
    }

    private class CabinetRouteDto
    {
        public string CabinetMac { get; set; } = string.Empty;
        public string OwnerHostIp { get; set; } = string.Empty;
        public string? ActualHostIp { get; set; }
    }
}
