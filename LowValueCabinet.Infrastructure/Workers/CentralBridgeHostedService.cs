using System.Net.Http.Json;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Entities.Settings;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LowValueCabinet.Infrastructure.Workers;

public class CentralBridgeHostedService : IHostedService, IDisposable
{
    private readonly ILogger<CentralBridgeHostedService> _logger;
    private readonly CentralMqttClient _centralClient;
    private readonly IRouteCacheService _routeCache;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly HttpClient _httpClient;
    private Timer? _syncTimer;
    private Timer? _registerTimer;
    private CancellationTokenSource? _cts;
    private MqttSettings? _settings;

    public CentralBridgeHostedService(
        ILogger<CentralBridgeHostedService> logger,
        CentralMqttClient centralClient,
        IRouteCacheService routeCache,
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpClientFactory)
    {
        _logger = logger;
        _centralClient = centralClient;
        _routeCache = routeCache;
        _scopeFactory = scopeFactory;
        _httpClient = httpClientFactory.CreateClient();
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _logger.LogInformation("启动中央桥接服务...");

        try
        {
            _settings = await GetSettingsAsync();

            if (_settings.CentralEnabled)
            {
                await _centralClient.ConnectAsync(_settings, _cts.Token);
                await RegisterWithCentralAsync(_cts.Token);
                await _routeCache.RefreshCacheAsync(_cts.Token);
            }
            else
            {
                _logger.LogInformation("中央桥接服务未启用（可在 MQTT 配置页面开启）");
            }

            var syncIntervalSeconds = Math.Max(_settings.SyncIntervalSeconds, 10);
            _syncTimer = new Timer(
                async _ => await _routeCache.RefreshCacheAsync(_cts.Token),
                null,
                TimeSpan.FromSeconds(syncIntervalSeconds),
                TimeSpan.FromSeconds(syncIntervalSeconds));

            // 定期重新注册（避免配置/绑定调整后需要重启才能同步到中央）
            _registerTimer = new Timer(
                async _ => await RegisterWithCentralAsync(_cts.Token),
                null,
                TimeSpan.FromSeconds(5),
                TimeSpan.FromMinutes(10));

            _logger.LogInformation("中央桥接服务启动完成");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "中央桥接服务启动失败");
        }
    }

    private async Task<MqttSettings> GetSettingsAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.MqttSettings.FirstOrDefaultAsync() ?? new MqttSettings();
    }

    private async Task RegisterWithCentralAsync(CancellationToken cancellationToken)
    {
        _settings = await GetSettingsAsync();

        if (!_settings.CentralEnabled)
            return;

        if (string.IsNullOrEmpty(_settings.ComputedRegisterApiUrl))
        {
            _logger.LogWarning("中央 Broker 未配置，跳过注册");
            return;
        }

        try
        {
            await _centralClient.ConnectAsync(_settings, cancellationToken);

            var nodeId = NodeIdentityHelper.GetNodeIdFromLocalIpv4(_settings.LocalHostIp);
            if (string.IsNullOrWhiteSpace(nodeId))
            {
                _logger.LogWarning("本机节点标识未配置：请在 MQTT 配置中选择“本机 IP”，系统将据此获取对应网口 MAC 作为 NodeId");
                return;
            }

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var weights = await db.Weights
                .Include(w => w.Cabinet)
                .Where(w => !string.IsNullOrEmpty(w.SensorId))
                .Select(w => new { w.SensorId, w.Name, CabinetMac = w.Cabinet != null ? w.Cabinet.SdCode : null })
                .ToListAsync(cancellationToken);

            var cabinets = await db.Cabinets
                .Where(c => !string.IsNullOrEmpty(c.SdCode))
                .Select(c => new { c.SdCode, c.Name })
                .ToListAsync(cancellationToken);

            var request = new
            {
                HostIp = nodeId,
                HostName = _settings.LocalHostName,
                Sensors = weights.Select(w => new { w.SensorId, w.Name, w.CabinetMac }).ToList(),
                Cabinets = cabinets.Select(c => new { CabinetMac = c.SdCode, c.Name }).ToList()
            };

            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, _settings.ComputedRegisterApiUrl);
            httpRequest.Content = JsonContent.Create(request);

            var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
            response.EnsureSuccessStatusCode();

            _logger.LogInformation("已向中央注册: {Sensors} sensors, {Cabinets} cabinets",
                weights.Count, cabinets.Count);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "向中央注册失败");
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("停止中央桥接服务...");

        _syncTimer?.Change(Timeout.Infinite, 0);
        _registerTimer?.Change(Timeout.Infinite, 0);
        _cts?.Cancel();

        await _centralClient.DisconnectAsync();
    }

    public void Dispose()
    {
        _syncTimer?.Dispose();
        _registerTimer?.Dispose();
        _cts?.Dispose();
    }
}
