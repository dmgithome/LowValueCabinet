using System.Net.Http.Json;
using LowValueCabinet.Application.Common;
using LowValueCabinet.Domain.Entities.Settings;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LowValueCabinet.Infrastructure.Workers;

/// <summary>
/// 中央心跳上报（统一设备监控）
/// - 仅在启用中央路由模式（MqttSettings.CentralEnabled=true）时工作
/// - 上报内容只用于监控，不参与路由决策（路由仍以 register/sync + MQTT 实际连接为准）
/// </summary>
public class CentralHeartbeatWorker : BackgroundService
{
    private readonly ILogger<CentralHeartbeatWorker> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly CentralMonitoringOptions _options;
    private readonly DeviceActivityTracker _activityTracker;

    public CentralHeartbeatWorker(
        ILogger<CentralHeartbeatWorker> logger,
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpClientFactory,
        IOptions<CentralMonitoringOptions> options,
        DeviceActivityTracker activityTracker)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _activityTracker = activityTracker;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("中央心跳上报已禁用（{Section}:Enabled=false）", CentralMonitoringOptions.SectionName);
            return;
        }

        var intervalSeconds = Math.Max(_options.HeartbeatIntervalSeconds, 5);
        var onlineTimeoutSeconds = Math.Max(_options.DeviceOnlineTimeoutSeconds, 10);

        _logger.LogInformation(
            "中央心跳上报任务启动，间隔: {IntervalSeconds}s，离线阈值: {OnlineTimeoutSeconds}s",
            intervalSeconds,
            onlineTimeoutSeconds);

        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SendHeartbeatAsync(onlineTimeoutSeconds, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "中央心跳上报异常");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(intervalSeconds), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        _logger.LogInformation("中央心跳上报任务已停止");
    }

    private async Task SendHeartbeatAsync(int onlineTimeoutSeconds, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var settings = await db.MqttSettings.FirstOrDefaultAsync(cancellationToken);
        if (settings == null || !settings.CentralEnabled)
        {
            return;
        }

        var nodeId = NodeIdentityHelper.GetNodeIdFromLocalIpv4(settings.LocalHostIp);
        if (string.IsNullOrWhiteSpace(nodeId))
        {
            _logger.LogDebug("心跳跳过：本机节点标识未配置（请在 MQTT 配置中选择本机 IP）");
            return;
        }

        var registerUrl = settings.ComputedRegisterApiUrl;
        if (string.IsNullOrWhiteSpace(registerUrl) || !Uri.TryCreate(registerUrl, UriKind.Absolute, out var registerUri))
        {
            _logger.LogDebug("心跳跳过：中央路由 RegisterApiUrl 未配置");
            return;
        }

        var apiBase = new Uri(registerUri.GetLeftPart(UriPartial.Authority));
        var heartbeatUri = new Uri(apiBase, "/api/routes/heartbeat");

        var now = DateTime.Now;
        var timeout = TimeSpan.FromSeconds(onlineTimeoutSeconds);

        var cabinets = await db.Cabinets
            .Where(c => !string.IsNullOrEmpty(c.SdCode))
            .Select(c => new { CabinetMac = c.SdCode!, c.Name })
            .ToListAsync(cancellationToken);

        var sensors = await (
                from w in db.Weights
                join c in db.Cabinets on w.CabinetId equals c.Id
                where !string.IsNullOrEmpty(w.SensorId)
                select new
                {
                    SensorId = w.SensorId!,
                    w.Name,
                    CabinetMac = c.SdCode
                })
            .ToListAsync(cancellationToken);

        var cabinetItems = cabinets.Select(c =>
        {
            DateTime? lastSeen = null;
            if (_activityTracker.TryGetCabinetLastSeen(c.CabinetMac, out var seenAt))
            {
                lastSeen = seenAt;
            }

            var isOnline = lastSeen != null && (now - lastSeen.Value) <= timeout;

            return new
            {
                CabinetMac = c.CabinetMac,
                Name = c.Name,
                IsOnline = isOnline,
                LastSeenAt = lastSeen
            };
        }).ToList();

        var sensorItems = sensors.Select(s =>
        {
            DateTime? lastSeen = null;
            if (_activityTracker.TryGetSensorLastSeen(s.SensorId, out var seenAt))
            {
                lastSeen = seenAt;
            }

            var isOnline = lastSeen != null && (now - lastSeen.Value) <= timeout;

            return new
            {
                SensorId = s.SensorId,
                Name = s.Name,
                CabinetMac = s.CabinetMac,
                IsOnline = isOnline,
                LastSeenAt = lastSeen
            };
        }).ToList();

        var request = new
        {
            HostIp = nodeId,
            HostName = settings.LocalHostName,
            SentAt = now,
            Sensors = sensorItems,
            Cabinets = cabinetItems
        };

        var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(10);

        using var response = await client.PostAsJsonAsync(heartbeatUri, request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogDebug(
                "心跳上报失败: {StatusCode} {ReasonPhrase}",
                (int)response.StatusCode,
                response.ReasonPhrase);
        }
    }
}

