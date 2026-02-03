using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Settings;

namespace LowValueCabinet.Application.Interfaces;

public interface IMqttSettingsService
{
    Task<MqttSettings> GetSettingsAsync();
    Task<Result> SaveSettingsAsync(MqttSettings settings);
    Task<MqttConnectionStatus> GetConnectionStatusAsync();
    Task<Result> ReconnectAsync();
    string? GetLocalIpAddress();
}

public class MqttConnectionStatus
{
    public bool LocalConnected { get; set; }
    public bool CentralConnected { get; set; }
    public bool CentralEnabled { get; set; }
    public string? LocalError { get; set; }
    public string? CentralError { get; set; }
}
