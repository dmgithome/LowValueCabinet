using System.Text.Json;
using LowValueCabinet.CentralRouter.Data;
using Microsoft.EntityFrameworkCore;

namespace LowValueCabinet.CentralRouter.Services;

public class RouterService
{
    private readonly ILogger<RouterService> _logger;
    private readonly RouterDbContext _db;
    private readonly MqttClientService _mqttClient;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public RouterService(
        ILogger<RouterService> logger,
        RouterDbContext db,
        MqttClientService mqttClient)
    {
        _logger = logger;
        _db = db;
        _mqttClient = mqttClient;
    }

    public async Task HandleUpstreamMessageAsync(string topic, string payload)
    {
        // topic 格式: cabinet/{sourceHostIp}/upstream/{msgType}
        // 或: cabinet/{sourceHostIp}/upstream/meshMsg/from/{cabinetMac}
        var parts = topic.Split('/');
        if (parts.Length < 4 || parts[0] != "cabinet" || parts[2] != "upstream")
        {
            _logger.LogWarning("无效的上行 topic: {Topic}", topic);
            return;
        }

        var sourceHostIp = parts[1];
        var msgType = string.Join("/", parts.Skip(3));

        string? sensorId = null;
        string? cabinetMac = null;

        try
        {
            using var doc = JsonDocument.Parse(payload);
            var root = doc.RootElement;

            sensorId = GetString(root, "sensorid") ?? GetString(root, "sensorId");
            cabinetMac = GetString(root, "cabinetMac");

            if (string.IsNullOrEmpty(cabinetMac) && msgType.StartsWith("meshMsg/from/"))
            {
                cabinetMac = msgType["meshMsg/from/".Length..];
            }
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "解析上行消息失败: {Payload}", payload);
            return;
        }

        string? ownerHostIp = null;

        if (!string.IsNullOrEmpty(sensorId))
        {
            var sensorRoute = await _db.SensorRoutes.FirstOrDefaultAsync(r => r.SensorId == sensorId);
            if (sensorRoute != null)
            {
                sensorRoute.ActualHostIp = sourceHostIp;
                sensorRoute.LastSeenAt = DateTime.Now;
                sensorRoute.UpdatedAt = DateTime.Now;
                ownerHostIp = sensorRoute.OwnerHostIp;

                if (sensorRoute.ActualHostIp != sensorRoute.OwnerHostIp)
                {
                    _logger.LogInformation(
                        "检测到 sensor {SensorId} 连错: 应属于 {Owner}, 实际连接 {Actual}",
                        sensorId, ownerHostIp, sourceHostIp);
                }
            }
            else
            {
                _logger.LogDebug("未注册的 sensor: {SensorId}, 来自 {Source}", sensorId, sourceHostIp);
            }
        }

        if (!string.IsNullOrEmpty(cabinetMac))
        {
            var cabinetRoute = await _db.CabinetRoutes.FirstOrDefaultAsync(r => r.CabinetMac == cabinetMac);
            if (cabinetRoute != null)
            {
                cabinetRoute.ActualHostIp = sourceHostIp;
                cabinetRoute.LastSeenAt = DateTime.Now;
                cabinetRoute.UpdatedAt = DateTime.Now;

                if (string.IsNullOrEmpty(ownerHostIp))
                {
                    ownerHostIp = cabinetRoute.OwnerHostIp;
                }
            }
        }

        await _db.SaveChangesAsync();

        if (!string.IsNullOrEmpty(ownerHostIp) && ownerHostIp != sourceHostIp)
        {
            var downstreamTopic = $"cabinet/{ownerHostIp}/downstream/{msgType}";
            await _mqttClient.PublishAsync(downstreamTopic, payload);
            _logger.LogDebug("路由消息: {Source} -> {Owner}, topic: {MsgType}", sourceHostIp, ownerHostIp, msgType);
        }
        else if (!string.IsNullOrEmpty(ownerHostIp))
        {
            _logger.LogDebug("消息已在正确位置: {Owner}, 无需路由", ownerHostIp);
        }
    }

    public async Task HandleDownstreamRequestAsync(string topic, string payload)
    {
        // topic 格式: cabinet/{requestingHostIp}/downstream/request/{targetCabinetMac}/{originalTopic...}
        // 例如: cabinet/192.168.1.100/downstream/request/AA:BB:CC:DD:EE:FF/meshMsg/to/AA:BB:CC:DD:EE:FF
        var parts = topic.Split('/');
        var requestIndex = Array.IndexOf(parts, "request");
        if (requestIndex < 0 || requestIndex + 2 >= parts.Length)
        {
            _logger.LogWarning("无效的下行请求 topic: {Topic}", topic);
            return;
        }

        var requestingHostIp = parts[1];
        var targetCabinetMac = parts[requestIndex + 1];
        var originalTopic = string.Join("/", parts.Skip(requestIndex + 2));

        var cabinetRoute = await _db.CabinetRoutes.FirstOrDefaultAsync(r => r.CabinetMac == targetCabinetMac);

        string targetHostIp;
        if (cabinetRoute?.ActualHostIp != null)
        {
            targetHostIp = cabinetRoute.ActualHostIp;
        }
        else if (cabinetRoute?.OwnerHostIp != null)
        {
            targetHostIp = cabinetRoute.OwnerHostIp;
        }
        else
        {
            _logger.LogWarning("未找到货柜路由: {CabinetMac}, 回退到请求方", targetCabinetMac);
            targetHostIp = requestingHostIp;
        }

        var downstreamTopic = $"cabinet/{targetHostIp}/downstream/{originalTopic}";
        await _mqttClient.PublishAsync(downstreamTopic, payload);
        _logger.LogDebug("下行请求路由: {Requesting} -> {Target} ({CabinetMac}), topic: {OriginalTopic}",
            requestingHostIp, targetHostIp, targetCabinetMac, originalTopic);
    }

    public async Task HandleDownstreamRouteAsync(string topic, string payload)
    {
        // topic 格式: cabinet/{requestingHostIp}/downstream/meshMsg/to/{cabinetMac}
        var parts = topic.Split('/');
        if (parts.Length < 6 || !topic.Contains("meshMsg/to/"))
        {
            return;
        }

        var meshToIndex = Array.IndexOf(parts, "to");
        if (meshToIndex < 0 || meshToIndex + 1 >= parts.Length)
        {
            return;
        }

        var targetCabinetMac = parts[meshToIndex + 1];
        var cabinetRoute = await _db.CabinetRoutes.FirstOrDefaultAsync(r => r.CabinetMac == targetCabinetMac);

        if (cabinetRoute?.ActualHostIp != null)
        {
            var actualTopic = $"cabinet/{cabinetRoute.ActualHostIp}/downstream/meshMsg/to/{targetCabinetMac}";
            await _mqttClient.PublishAsync(actualTopic, payload);
            _logger.LogDebug("下行路由: {Target} 实际在 {Actual}", targetCabinetMac, cabinetRoute.ActualHostIp);
        }
    }

    private static string? GetString(JsonElement element, string name)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return property.Value.ValueKind == JsonValueKind.String
                    ? property.Value.GetString()
                    : property.Value.ToString();
            }
        }
        return null;
    }
}
