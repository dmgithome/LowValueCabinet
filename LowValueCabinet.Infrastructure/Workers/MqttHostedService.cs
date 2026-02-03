using LowValueCabinet.Domain.Entities.Settings;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LowValueCabinet.Infrastructure.Workers;

public class MqttHostedService : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<MqttHostedService> _logger;
    private MqttService? _mqttService;

    public MqttHostedService(
        IServiceProvider serviceProvider,
        ILogger<MqttHostedService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            var settings = await GetOrCreateSettingsAsync();

            if (!settings.LocalEnabled)
            {
                _logger.LogInformation("MQTT 服务已禁用，跳过启动");
                return;
            }

            _mqttService = _serviceProvider.GetRequiredService<MqttService>();
            await _mqttService.StartAsync(settings);
            _logger.LogInformation("MQTT 托管服务启动完成");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MQTT 托管服务启动失败");
        }
    }

    private async Task<MqttSettings> GetOrCreateSettingsAsync()
    {
        using var scope = _serviceProvider.CreateScope();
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

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_mqttService != null)
        {
            try
            {
                await _mqttService.StopAsync();
                _logger.LogInformation("MQTT 托管服务已停止");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "MQTT 托管服务停止时发生错误");
            }
        }
    }
}
