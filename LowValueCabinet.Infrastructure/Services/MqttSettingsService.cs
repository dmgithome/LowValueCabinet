using System.Net.NetworkInformation;
using System.Net.Sockets;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Settings;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LowValueCabinet.Infrastructure.Services;

public class MqttSettingsService : IMqttSettingsService
{
    private readonly ILogger<MqttSettingsService> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly MqttService _mqttService;
    private readonly CentralMqttClient _centralMqttClient;

    public MqttSettingsService(
        ILogger<MqttSettingsService> logger,
        IServiceScopeFactory scopeFactory,
        MqttService mqttService,
        CentralMqttClient centralMqttClient)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
        _mqttService = mqttService;
        _centralMqttClient = centralMqttClient;
    }

    public async Task<MqttSettings> GetSettingsAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var settings = await db.MqttSettings.FirstOrDefaultAsync();
        if (settings == null)
        {
            settings = new MqttSettings
            {
                LocalEnabled = true,
                LocalPort = 1883,
                CentralEnabled = false,
                CentralPort = 1883,
                SyncIntervalSeconds = 60,
                ReconnectIntervalSeconds = 5
            };
            db.MqttSettings.Add(settings);
            await db.SaveChangesAsync();
        }

        return settings;
    }

    public async Task<Result> SaveSettingsAsync(MqttSettings settings)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var existing = await db.MqttSettings.FirstOrDefaultAsync();
            if (existing == null)
            {
                settings.CreatedAt = DateTime.Now;
                settings.UpdatedAt = DateTime.Now;
                db.MqttSettings.Add(settings);
            }
            else
            {
                existing.LocalEnabled = settings.LocalEnabled;
                existing.LocalPort = settings.LocalPort;
                existing.CentralEnabled = settings.CentralEnabled;
                existing.CentralHost = settings.CentralHost;
                existing.CentralPort = settings.CentralPort;
                existing.CentralUsername = settings.CentralUsername;
                existing.CentralPassword = settings.CentralPassword;
                existing.LocalHostIp = settings.LocalHostIp;
                existing.LocalHostName = settings.LocalHostName;
                existing.RegisterApiUrl = settings.RegisterApiUrl;
                existing.SyncApiUrl = settings.SyncApiUrl;
                existing.SyncIntervalSeconds = settings.SyncIntervalSeconds;
                existing.ReconnectIntervalSeconds = settings.ReconnectIntervalSeconds;
                existing.UpdatedAt = DateTime.Now;
            }

            await db.SaveChangesAsync();
            _logger.LogInformation("MQTT 配置已保存");
            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "保存 MQTT 配置失败");
            return Result.Failure($"保存失败: {ex.Message}");
        }
    }

    public Task<MqttConnectionStatus> GetConnectionStatusAsync()
    {
        return Task.FromResult(new MqttConnectionStatus
        {
            LocalConnected = _mqttService.IsAvailable,
            LocalError = _mqttService.LastError,
            CentralEnabled = _centralMqttClient.IsEnabled,
            CentralConnected = _centralMqttClient.IsConnected,
            CentralError = _centralMqttClient.LastError
        });
    }

    public async Task<Result> ReconnectAsync()
    {
        try
        {
            var settings = await GetSettingsAsync();

            await _mqttService.RestartAsync(settings);

            if (settings.CentralEnabled)
            {
                await _centralMqttClient.RestartAsync(settings);
            }
            else
            {
                await _centralMqttClient.DisconnectAsync();
            }

            _logger.LogInformation("MQTT 服务已重新连接");
            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MQTT 重新连接失败");
            return Result.Failure($"重新连接失败: {ex.Message}");
        }
    }

    public string? GetLocalIpAddress()
    {
        try
        {
            var networkInterfaces = NetworkInterface.GetAllNetworkInterfaces()
                .Where(ni => ni.OperationalStatus == OperationalStatus.Up
                             && ni.NetworkInterfaceType != NetworkInterfaceType.Loopback
                             && ni.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                .OrderByDescending(ni => ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
                .ThenByDescending(ni => ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);

            foreach (var ni in networkInterfaces)
            {
                var ipProps = ni.GetIPProperties();
                var ipv4Address = ipProps.UnicastAddresses
                    .FirstOrDefault(addr => addr.Address.AddressFamily == AddressFamily.InterNetwork
                                            && !addr.Address.ToString().StartsWith("169.254"));

                if (ipv4Address != null)
                {
                    return ipv4Address.Address.ToString();
                }
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "获取本机 IP 地址失败");
            return null;
        }
    }
}
