using System.Text;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Settings;
using Microsoft.Extensions.Logging;
using MQTTnet;
using MQTTnet.Server;

namespace LowValueCabinet.Infrastructure.Services;

public class MqttService : IMqttService, IDisposable
{
    private readonly ILogger<MqttService> _logger;
    private readonly IMqttInboundService _inboundService;
    private MqttServer? _mqttServer;
    private bool _isStarted;
    private string? _lastError;
    private int _currentPort;
    private string? _currentUsername;
    private string? _currentPassword;

    public MqttService(
        ILogger<MqttService> logger,
        IMqttInboundService inboundService)
    {
        _logger = logger;
        _inboundService = inboundService;
    }

    public bool IsAvailable => _isStarted && _mqttServer != null;
    public string? LastError => _lastError;

    public async Task StartAsync(MqttSettings settings)
    {
        if (!settings.LocalEnabled)
        {
            _logger.LogInformation("MQTT 服务已禁用");
            return;
        }

        if (_isStarted)
            return;

        try
        {
            _currentPort = settings.LocalPort;
            _currentUsername = settings.LocalUsername;
            _currentPassword = settings.LocalPassword;

            var optionsBuilder = new MqttServerOptionsBuilder()
                .WithDefaultEndpoint()
                .WithDefaultEndpointPort(_currentPort);

            var mqttFactory = new MqttFactory();
            _mqttServer = mqttFactory.CreateMqttServer(optionsBuilder.Build());

            _mqttServer.ValidatingConnectionAsync += e =>
            {
                if (!string.IsNullOrEmpty(_currentUsername))
                {
                    if (e.UserName != _currentUsername || e.Password != _currentPassword)
                    {
                        e.ReasonCode = MQTTnet.Protocol.MqttConnectReasonCode.BadUserNameOrPassword;
                        _logger.LogWarning("MQTT 客户端认证失败: {ClientId}", e.ClientId);
                    }
                }
                return Task.CompletedTask;
            };

            _mqttServer.ClientConnectedAsync += e =>
            {
                _logger.LogInformation("MQTT 客户端连接: {ClientId}", e.ClientId);
                return Task.CompletedTask;
            };

            _mqttServer.ClientDisconnectedAsync += e =>
            {
                _logger.LogInformation("MQTT 客户端断开: {ClientId}", e.ClientId);
                return Task.CompletedTask;
            };

            _mqttServer.InterceptingPublishAsync += HandleInterceptingPublishAsync;

            await _mqttServer.StartAsync();
            _isStarted = true;
            _lastError = null;

            _logger.LogInformation("MQTT 服务器启动成功，端口: {Port}", _currentPort);
        }
        catch (Exception ex)
        {
            _lastError = ex.Message;
            _logger.LogError(ex, "MQTT 服务器启动失败");
            throw;
        }
    }

    private async Task HandleInterceptingPublishAsync(InterceptingPublishEventArgs args)
    {
        if (args.ApplicationMessage == null)
            return;

        try
        {
            var topic = args.ApplicationMessage.Topic;
            var payloadSegment = args.ApplicationMessage.PayloadSegment;
            var payload = payloadSegment.Array != null
                ? Encoding.UTF8.GetString(payloadSegment.Array, payloadSegment.Offset, payloadSegment.Count)
                : string.Empty;

            if (!string.IsNullOrWhiteSpace(topic) && !string.IsNullOrWhiteSpace(payload))
            {
                await _inboundService.HandleMessageAsync(topic, payload);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MQTT 入站消息处理异常");
        }
    }

    public async Task StopAsync()
    {
        if (_mqttServer != null && _isStarted)
        {
            await _mqttServer.StopAsync();
            _mqttServer.Dispose();
            _mqttServer = null;
            _isStarted = false;
            _logger.LogInformation("MQTT 服务器已停止");
        }
    }

    public async Task RestartAsync(MqttSettings settings)
    {
        _logger.LogInformation("正在重启 MQTT 服务...");
        await StopAsync();
        await Task.Delay(500);
        await StartAsync(settings);
    }

    public async Task<Result> PublishAsync(string topic, string payload)
    {
        if (!IsAvailable)
        {
            _logger.LogWarning("MQTT 服务不可用，无法发布消息到 {Topic}", topic);
            return Result.Failure("MQTT 服务不可用");
        }

        try
        {
            var message = new MqttApplicationMessageBuilder()
                .WithTopic(topic)
                .WithPayload(payload)
                .Build();

            await _mqttServer!.InjectApplicationMessage(
                new InjectedMqttApplicationMessage(message)
                {
                    SenderClientId = "LowValueCabinet.Server"
                });

            _logger.LogDebug("MQTT 消息已发布: {Topic}", topic);
            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MQTT 消息发布失败: {Topic}", topic);
            return Result.Failure($"发布失败: {ex.Message}");
        }
    }

    public async Task<Result> PublishWithRetryAsync(string topic, string payload, int retryCount = 2)
    {
        for (var i = 0; i <= retryCount; i++)
        {
            var result = await PublishAsync(topic, payload);
            if (result.IsSuccess)
                return result;

            if (i < retryCount)
                await Task.Delay(500 * (i + 1));
        }

        return Result.Failure($"发布失败，已重试 {retryCount} 次");
    }

    public void Dispose()
    {
        _mqttServer?.Dispose();
    }
}
