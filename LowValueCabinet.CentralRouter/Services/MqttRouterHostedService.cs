using Microsoft.Extensions.Options;

namespace LowValueCabinet.CentralRouter.Services;

public class MqttRouterHostedService : IHostedService
{
    private readonly ILogger<MqttRouterHostedService> _logger;
    private readonly MqttClientService _mqttClient;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RouterOptions _routerOptions;

    public MqttRouterHostedService(
        ILogger<MqttRouterHostedService> logger,
        MqttClientService mqttClient,
        IServiceScopeFactory scopeFactory,
        IOptions<RouterOptions> routerOptions)
    {
        _logger = logger;
        _mqttClient = mqttClient;
        _scopeFactory = scopeFactory;
        _routerOptions = routerOptions.Value;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("启动中央路由服务...");

        _mqttClient.OnMessageReceived += HandleMessageAsync;

        try
        {
            await _mqttClient.ConnectAsync(cancellationToken);
            await _mqttClient.SubscribeAsync(_routerOptions.UpstreamTopicPattern, cancellationToken);
            await _mqttClient.SubscribeAsync("cabinet/+/downstream/request/#", cancellationToken);
            _logger.LogInformation("中央路由服务启动完成");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "中央路由服务启动失败");
            throw;
        }
    }

    private async Task HandleMessageAsync(string topic, string payload)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var routerService = scope.ServiceProvider.GetRequiredService<RouterService>();

            if (topic.Contains("/upstream/"))
            {
                await routerService.HandleUpstreamMessageAsync(topic, payload);
            }
            else if (topic.Contains("/downstream/request/"))
            {
                await routerService.HandleDownstreamRequestAsync(topic, payload);
            }
            else if (topic.Contains("/downstream/"))
            {
                await routerService.HandleDownstreamRouteAsync(topic, payload);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "处理消息异常: {Topic}", topic);
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("停止中央路由服务...");
        await _mqttClient.DisconnectAsync();
    }
}
