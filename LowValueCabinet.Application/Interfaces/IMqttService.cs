using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Settings;

namespace LowValueCabinet.Application.Interfaces;

public interface IMqttService
{
    Task<Result> PublishAsync(string topic, string payload);
    Task<Result> PublishWithRetryAsync(string topic, string payload, int retryCount = 2);
    bool IsAvailable { get; }
    string? LastError { get; }
    Task StartAsync(MqttSettings settings);
    Task StopAsync();
    Task RestartAsync(MqttSettings settings);
}
