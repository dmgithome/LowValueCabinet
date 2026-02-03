using LowValueCabinet.Domain.Entities.Settings;

namespace LowValueCabinet.Application.Interfaces;

public interface ICentralMqttClient
{
    bool IsConnected { get; }
    bool IsEnabled { get; }
    string? LastError { get; }
    Task ConnectAsync(MqttSettings settings, CancellationToken cancellationToken = default);
    Task DisconnectAsync();
    Task RestartAsync(MqttSettings settings, CancellationToken cancellationToken = default);
    Task PublishUpstreamAsync(string topic, string payload, CancellationToken cancellationToken = default);
    Task PublishDownstreamAsync(string targetHostIp, string topic, string payload, CancellationToken cancellationToken = default);
    Task PublishDownstreamRequestAsync(string targetCabinetMac, string topic, string payload, CancellationToken cancellationToken = default);
}
