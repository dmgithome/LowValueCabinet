using System.Text;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Entities.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MQTTnet;
using MQTTnet.Client;

namespace LowValueCabinet.Infrastructure.Services;

public class CentralMqttClient : ICentralMqttClient, IDisposable
{
    private readonly ILogger<CentralMqttClient> _logger;
    private readonly IServiceProvider _serviceProvider;
    private IMqttService? _localMqttService;
    private IMqttClient? _client;
    private bool _isConnected;
    private bool _isEnabled;
    private string? _downstreamTopic;
    private string? _lastError;
    private string? _localNodeId;
    private int _reconnectIntervalSeconds = 5;

    public event Func<string, string, Task>? OnDownstreamReceived;

    public CentralMqttClient(
        ILogger<CentralMqttClient> logger,
        IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
    }

    private IMqttService LocalMqttService => _localMqttService ??= _serviceProvider.GetRequiredService<IMqttService>();

    public bool IsConnected => _isConnected && _client?.IsConnected == true;
    public bool IsEnabled => _isEnabled;
    public string? LastError => _lastError;

    public async Task ConnectAsync(MqttSettings settings, CancellationToken cancellationToken = default)
    {
        _isEnabled = settings.CentralEnabled;
        
        if (!settings.CentralEnabled)
        {
            _logger.LogInformation("中央 Broker 已禁用");
            return;
        }

        if (string.IsNullOrEmpty(settings.CentralHost))
        {
            _lastError = "中央 Broker 主机地址未配置";
            _logger.LogWarning(_lastError);
            return;
        }

        if (_client != null && _client.IsConnected)
            return;

        _localNodeId = NodeIdentityHelper.GetNodeIdFromLocalIpv4(settings.LocalHostIp);
        if (string.IsNullOrWhiteSpace(_localNodeId))
        {
            _lastError = "本机节点标识未配置：请在 MQTT 配置中选择“本机 IP”，系统将据此获取对应网口 MAC 作为 NodeId";
            _logger.LogWarning(_lastError);
            return;
        }

        _reconnectIntervalSeconds = settings.ReconnectIntervalSeconds;

        var factory = new MqttFactory();
        _client = factory.CreateMqttClient();

        var optionsBuilder = new MqttClientOptionsBuilder()
            .WithTcpServer(settings.CentralHost, settings.CentralPort)
            .WithClientId($"LVC-{_localNodeId}-{Guid.NewGuid().ToString()[..8]}")
            .WithCleanSession();

        if (!string.IsNullOrEmpty(settings.CentralUsername))
        {
            optionsBuilder.WithCredentials(settings.CentralUsername, settings.CentralPassword);
        }

        _client.ApplicationMessageReceivedAsync += HandleDownstreamMessageAsync;

        _client.DisconnectedAsync += async e =>
        {
            _isConnected = false;
            _logger.LogWarning("中央 Broker 断开: {Reason}", e.Reason);

            if (!cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(_reconnectIntervalSeconds), cancellationToken);
                try
                {
                    await _client.ConnectAsync(optionsBuilder.Build(), cancellationToken);
                    _isConnected = true;
                    _lastError = null;
                    await ResubscribeAsync(cancellationToken);
                }
                catch (Exception ex)
                {
                    _lastError = ex.Message;
                    _logger.LogError(ex, "中央 Broker 重连失败");
                }
            }
        };

        try
        {
            await _client.ConnectAsync(optionsBuilder.Build(), cancellationToken);
            _isConnected = true;
            _lastError = null;

            _downstreamTopic = $"cabinet/{_localNodeId}/downstream/#";
            var subscribeOptions = new MqttClientSubscribeOptionsBuilder()
                .WithTopicFilter(_downstreamTopic)
                .Build();
            await _client.SubscribeAsync(subscribeOptions, cancellationToken);

            _logger.LogInformation("中央 Broker 连接成功: {Host}:{Port}, 订阅: {Topic}",
                settings.CentralHost, settings.CentralPort, _downstreamTopic);
        }
        catch (Exception ex)
        {
            _lastError = ex.Message;
            _logger.LogError(ex, "中央 Broker 连接失败");
            throw;
        }
    }

    public async Task RestartAsync(MqttSettings settings, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("正在重启中央 Broker 连接...");
        await DisconnectAsync();
        _client?.Dispose();
        _client = null;
        await Task.Delay(500, cancellationToken);
        await ConnectAsync(settings, cancellationToken);
    }

    public async Task PublishUpstreamAsync(string topic, string payload, CancellationToken cancellationToken = default)
    {
        if (!IsConnected)
        {
            _logger.LogWarning("中央 Broker 未连接，无法发布上行消息");
            return;
        }

        var upstreamTopic = $"cabinet/{_localNodeId}/upstream/{topic}";
        var message = new MqttApplicationMessageBuilder()
            .WithTopic(upstreamTopic)
            .WithPayload(payload)
            .Build();

        await _client!.PublishAsync(message, cancellationToken);
        _logger.LogDebug("上行消息已发布: {Topic}", upstreamTopic);
    }

    public async Task PublishDownstreamAsync(string targetHostIp, string topic, string payload, CancellationToken cancellationToken = default)
    {
        if (!IsConnected)
        {
            _logger.LogWarning("中央 Broker 未连接，无法发布下行消息");
            return;
        }

        var downstreamTopic = $"cabinet/{targetHostIp}/downstream/{topic}";
        var message = new MqttApplicationMessageBuilder()
            .WithTopic(downstreamTopic)
            .WithPayload(payload)
            .Build();

        await _client!.PublishAsync(message, cancellationToken);
        _logger.LogDebug("下行消息已发布: {Topic}", downstreamTopic);
    }

    public async Task PublishDownstreamRequestAsync(string targetCabinetMac, string topic, string payload, CancellationToken cancellationToken = default)
    {
        if (!IsConnected)
        {
            _logger.LogWarning("中央 Broker 未连接，无法发布下行请求");
            return;
        }

        var requestTopic = $"cabinet/{_localNodeId}/downstream/request/{targetCabinetMac}/{topic}";
        var message = new MqttApplicationMessageBuilder()
            .WithTopic(requestTopic)
            .WithPayload(payload)
            .Build();

        await _client!.PublishAsync(message, cancellationToken);
        _logger.LogDebug("下行请求已发布: {Topic}", requestTopic);
    }

    private async Task ResubscribeAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(_downstreamTopic) || _client == null)
            return;

        try
        {
            var subscribeOptions = new MqttClientSubscribeOptionsBuilder()
                .WithTopicFilter(_downstreamTopic)
                .Build();
            await _client.SubscribeAsync(subscribeOptions, cancellationToken);
            _logger.LogInformation("重连后重新订阅: {Topic}", _downstreamTopic);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "重新订阅失败: {Topic}", _downstreamTopic);
        }
    }

    private async Task HandleDownstreamMessageAsync(MqttApplicationMessageReceivedEventArgs args)
    {
        var topic = args.ApplicationMessage.Topic;
        var payload = args.ApplicationMessage.PayloadSegment.Array != null
            ? Encoding.UTF8.GetString(
                args.ApplicationMessage.PayloadSegment.Array,
                args.ApplicationMessage.PayloadSegment.Offset,
                args.ApplicationMessage.PayloadSegment.Count)
            : string.Empty;

        var prefix = $"cabinet/{_localNodeId}/downstream/";
        if (!topic.StartsWith(prefix))
            return;

        var localTopic = topic[prefix.Length..];
        _logger.LogDebug("收到中央下行消息: {Topic} -> 本地 {LocalTopic}", topic, localTopic);

        await LocalMqttService.PublishAsync(localTopic, payload);

        if (OnDownstreamReceived != null)
        {
            await OnDownstreamReceived.Invoke(localTopic, payload);
        }
    }

    public async Task DisconnectAsync()
    {
        if (_client != null && _client.IsConnected)
        {
            await _client.DisconnectAsync();
            _isConnected = false;
            _logger.LogInformation("中央 Broker 已断开");
        }
    }

    public void Dispose()
    {
        _client?.Dispose();
    }
}
