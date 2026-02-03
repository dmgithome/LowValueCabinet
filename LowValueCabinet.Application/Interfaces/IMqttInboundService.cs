namespace LowValueCabinet.Application.Interfaces;

/// <summary>
/// MQTT 入站消息处理
/// </summary>
public interface IMqttInboundService
{
    Task HandleMessageAsync(string topic, string payload);
}
