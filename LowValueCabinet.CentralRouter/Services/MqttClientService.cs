using System.Text;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Client;

namespace LowValueCabinet.CentralRouter.Services;

public class MqttClientService : IDisposable
{
    private readonly ILogger<MqttClientService> _logger;
    private readonly MqttOptions _options;
    private IMqttClient? _client;
    private bool _isConnected;
    private readonly List<string> _subscribedTopics = new();
    private readonly object _topicsLock = new();

    public event Func<string, string, Task>? OnMessageReceived;

    public MqttClientService(ILogger<MqttClientService> logger, IOptions<MqttOptions> options)
    {
        _logger = logger;
        _options = options.Value;
    }

    public bool IsConnected => _isConnected && _client?.IsConnected == true;

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        if (_client != null && _client.IsConnected)
            return;

        var factory = new MqttFactory();
        _client = factory.CreateMqttClient();

        var optionsBuilder = new MqttClientOptionsBuilder()
            .WithTcpServer(_options.Host, _options.Port)
            .WithClientId(_options.ClientId)
            .WithCleanSession();

        if (!string.IsNullOrEmpty(_options.Username))
        {
            optionsBuilder.WithCredentials(_options.Username, _options.Password);
        }

        _client.ApplicationMessageReceivedAsync += HandleMessageAsync;

        _client.DisconnectedAsync += async e =>
        {
            _isConnected = false;
            _logger.LogWarning("MQTT 断开连接: {Reason}", e.Reason);

            if (!cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
                try
                {
                    await _client.ConnectAsync(optionsBuilder.Build(), cancellationToken);
                    _isConnected = true;
                    await ResubscribeAllAsync(cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "MQTT 重连失败");
                }
            }
        };

        try
        {
            await _client.ConnectAsync(optionsBuilder.Build(), cancellationToken);
            _isConnected = true;
            _logger.LogInformation("MQTT 连接成功: {Host}:{Port}", _options.Host, _options.Port);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MQTT 连接失败");
            throw;
        }
    }

    public async Task SubscribeAsync(string topicPattern, CancellationToken cancellationToken = default)
    {
        if (_client == null || !_client.IsConnected)
        {
            throw new InvalidOperationException("MQTT 客户端未连接");
        }

        var subscribeOptions = new MqttClientSubscribeOptionsBuilder()
            .WithTopicFilter(topicPattern)
            .Build();

        await _client.SubscribeAsync(subscribeOptions, cancellationToken);

        lock (_topicsLock)
        {
            if (!_subscribedTopics.Contains(topicPattern))
            {
                _subscribedTopics.Add(topicPattern);
            }
        }

        _logger.LogInformation("已订阅: {Topic}", topicPattern);
    }

    private async Task ResubscribeAllAsync(CancellationToken cancellationToken)
    {
        List<string> topics;
        lock (_topicsLock)
        {
            topics = _subscribedTopics.ToList();
        }

        foreach (var topic in topics)
        {
            try
            {
                var subscribeOptions = new MqttClientSubscribeOptionsBuilder()
                    .WithTopicFilter(topic)
                    .Build();
                await _client!.SubscribeAsync(subscribeOptions, cancellationToken);
                _logger.LogInformation("重连后重新订阅: {Topic}", topic);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "重新订阅失败: {Topic}", topic);
            }
        }
    }

    public async Task PublishAsync(string topic, string payload, CancellationToken cancellationToken = default)
    {
        if (_client == null || !_client.IsConnected)
        {
            _logger.LogWarning("MQTT 未连接，无法发布消息到 {Topic}", topic);
            return;
        }

        var message = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(payload)
            .Build();

        await _client.PublishAsync(message, cancellationToken);
        _logger.LogDebug("已发布消息到 {Topic}", topic);
    }

    private async Task HandleMessageAsync(MqttApplicationMessageReceivedEventArgs args)
    {
        var topic = args.ApplicationMessage.Topic;
        var payload = args.ApplicationMessage.PayloadSegment.Array != null
            ? Encoding.UTF8.GetString(
                args.ApplicationMessage.PayloadSegment.Array,
                args.ApplicationMessage.PayloadSegment.Offset,
                args.ApplicationMessage.PayloadSegment.Count)
            : string.Empty;

        if (OnMessageReceived != null)
        {
            await OnMessageReceived.Invoke(topic, payload);
        }
    }

    public async Task DisconnectAsync()
    {
        if (_client != null && _client.IsConnected)
        {
            await _client.DisconnectAsync();
            _isConnected = false;
            _logger.LogInformation("MQTT 已断开");
        }
    }

    public void Dispose()
    {
        _client?.Dispose();
    }
}
