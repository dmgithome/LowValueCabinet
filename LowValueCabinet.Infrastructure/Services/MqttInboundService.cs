using System.Text.Json;
using LowValueCabinet.Application.Common;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Entities.Device;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LowValueCabinet.Infrastructure.Services;

/// <summary>
/// MQTT 入站消息处理
/// </summary>
public class MqttInboundService : IMqttInboundService
{
    private readonly ILogger<MqttInboundService> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IGoodsNumChangedService _goodsNumChangedService;
    private readonly ICentralMqttClient _centralMqttClient;
    private readonly ILocalOwnershipCache _ownershipCache;
    private readonly DeviceActivityTracker _activityTracker;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public MqttInboundService(
        ILogger<MqttInboundService> logger,
        IServiceScopeFactory scopeFactory,
        IGoodsNumChangedService goodsNumChangedService,
        ICentralMqttClient centralMqttClient,
        ILocalOwnershipCache ownershipCache,
        DeviceActivityTracker activityTracker)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
        _goodsNumChangedService = goodsNumChangedService;
        _centralMqttClient = centralMqttClient;
        _ownershipCache = ownershipCache;
        _activityTracker = activityTracker;
    }

    public async Task HandleMessageAsync(string topic, string payload)
    {
        if (string.IsNullOrWhiteSpace(topic) || string.IsNullOrWhiteSpace(payload))
        {
            return;
        }

        try
        {
            string? sensorId = null;
            string? cabinetMac = null;

            if (topic == "sensorValue" || topic == "cabinetInfo" || topic.StartsWith("meshMsg/from/"))
            {
                (sensorId, cabinetMac) = ExtractIdentifiers(payload, topic);
            }

            if (!string.IsNullOrEmpty(sensorId))
            {
                var isLocal = _ownershipCache.IsSensorLocal(sensorId);
                if (!isLocal)
                {
                    await ForwardToentralIfEnabledAsync(topic, payload, sensorId);
                    return;
                }
            }
            else if (!string.IsNullOrEmpty(cabinetMac))
            {
                var isLocal = _ownershipCache.IsCabinetLocal(cabinetMac);
                if (!isLocal)
                {
                    await ForwardCabinetInfoIfEnabledAsync(topic, payload, cabinetMac);
                    return;
                }
            }

            if (topic == "sensorValue")
            {
                await HandleSensorValueAsync(payload, cabinetMacFromTopic: null);
                return;
            }

            if (topic == "cabinetInfo")
            {
                await HandleCabinetInfoAsync(payload);
                return;
            }

            if (topic.StartsWith("meshMsg/from/", StringComparison.OrdinalIgnoreCase))
            {
                var cabinetMacFromTopic = topic["meshMsg/from/".Length..];
                await HandleMeshMessageAsync(payload, cabinetMacFromTopic);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MQTT 入站处理异常: Topic={Topic}", topic);
        }
    }

    private async Task ForwardCabinetInfoIfEnabledAsync(string topic, string payload, string cabinetMac)
    {
        if (!_centralMqttClient.IsEnabled || !_centralMqttClient.IsConnected)
        {
            _logger.LogWarning("丢弃不属于本机的 cabinet 消息: {CabinetMac}，中央路由未启用或未连接", cabinetMac);
            return;
        }

        await _centralMqttClient.PublishUpstreamAsync(topic, payload);
        _logger.LogDebug("已转发 cabinet {CabinetMac} 消息到中央", cabinetMac);
    }

    private async Task ForwardToentralIfEnabledAsync(string topic, string payload, string sensorId)
    {
        if (!_centralMqttClient.IsEnabled || !_centralMqttClient.IsConnected)
        {
            _logger.LogWarning("丢弃不属于本机的 sensor 消息: {SensorId}，中央路由未启用或未连接", sensorId);
            return;
        }

        await _centralMqttClient.PublishUpstreamAsync(topic, payload);
        _logger.LogDebug("已转发 sensor {SensorId} 消息到中央", sensorId);
    }

    private static (string? sensorId, string? cabinetMac) ExtractIdentifiers(string payload, string topic)
    {
        try
        {
            using var doc = JsonDocument.Parse(payload);
            var root = doc.RootElement;

            var sensorId = NormalizeMacOrNull(
                GetString(root, "sensorid") ?? GetString(root, "sensorId") ?? GetString(root, "weightMac"));
            var cabinetMac = NormalizeMacOrNull(GetString(root, "cabinetMac"));

            if (string.IsNullOrEmpty(cabinetMac) && topic.StartsWith("meshMsg/from/"))
            {
                cabinetMac = NormalizeMacOrNull(topic["meshMsg/from/".Length..]);
            }

            return (sensorId, cabinetMac);
        }
        catch
        {
            return (null, null);
        }
    }

    private async Task HandleMeshMessageAsync(string payload, string? cabinetMacFromTopic)
    {
        using var doc = JsonDocument.Parse(payload);
        var root = doc.RootElement;

        var msgType = GetString(root, "msgType");
        if (string.IsNullOrWhiteSpace(msgType))
        {
            return;
        }

        if (string.Equals(msgType, "sensorValue", StringComparison.OrdinalIgnoreCase))
        {
            await HandleSensorValueAsync(payload, cabinetMacFromTopic);
            return;
        }

        if (string.Equals(msgType, "cabinetInfo", StringComparison.OrdinalIgnoreCase))
        {
            await HandleCabinetInfoAsync(payload);
            return;
        }

        if (string.Equals(msgType, "returnWeightMac", StringComparison.OrdinalIgnoreCase))
        {
            await HandleReturnWeightMacAsync(root, cabinetMacFromTopic);
        }
    }

    private async Task HandleReturnWeightMacAsync(JsonElement root, string? cabinetMacFromTopic)
    {
        // 旧项目协议：meshMsg/from/{cabinetMac} 上行 returnWeightMac
        // 典型字段：weightMac、weightName（可选 subCode、oldOTAVersion 等）
        var sensorIdRaw = GetString(root, "weightMac") ?? GetString(root, "sensorid");
        if (string.IsNullOrWhiteSpace(sensorIdRaw))
        {
            return;
        }

        if (!TextRules.TryNormalizeMac(sensorIdRaw, out var sensorId))
        {
            _logger.LogWarning("发现货位上报的 sensorId 非法，已忽略: {SensorId}", sensorIdRaw);
            return;
        }

        var cabinetMac = NormalizeMacOrNull(GetString(root, "cabinetMac")) ?? NormalizeMacOrNull(cabinetMacFromTopic);
        var weightNameRaw = GetString(root, "weightName") ?? GetString(root, "name");
        var weightName = TextRules.NormalizeOptionalName(weightNameRaw);
        var subCode = GetString(root, "subCode");
        var firmwareVersion = GetString(root, "oldOTAVersion") ?? GetString(root, "firmwareVersion");

        _activityTracker.MarkSensorSeen(sensorId!);
        if (!string.IsNullOrWhiteSpace(cabinetMac))
        {
            _activityTracker.MarkCabinetSeen(cabinetMac);
        }

        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Upsert：同一货柜下，同一 sensorId 视为同一条“发现货位”记录
        var existing = await context.NeighborSensors
            .FirstOrDefaultAsync(x => x.SensorId == sensorId && x.CabinetMac == cabinetMac);

        if (existing == null)
        {
            context.NeighborSensors.Add(new NeighborSensor
            {
                SensorId = sensorId,
                CabinetMac = cabinetMac,
                Name = weightName,
                SubCode = subCode,
                FirmwareVersion = firmwareVersion,
                DiscoveredAt = DateTime.Now
            });
        }
        else
        {
            existing.Name = weightName;
            existing.SubCode = subCode;
            existing.FirmwareVersion = firmwareVersion;
            existing.DiscoveredAt = DateTime.Now;
        }

        await context.SaveChangesAsync();

        // 连接状态：能标正常就标（如果 Weight 尚未建档，这里会返回失败但不影响发现落库）
        await MarkWeightOnlineAsync(sensorId!);

        if (!string.IsNullOrWhiteSpace(cabinetMac))
        {
            await MarkCabinetOnlineAsync(cabinetMac);
        }
    }

    private async Task HandleSensorValueAsync(string payload, string? cabinetMacFromTopic)
    {
        if (!TryParseSensorValue(payload, cabinetMacFromTopic, out var sensorValue))
        {
            return;
        }

        _activityTracker.MarkSensorSeen(sensorValue.SensorId, sensorValue.ReceivedAt);

        await _goodsNumChangedService.AddSensorValueAsync(sensorValue);

        if (!string.IsNullOrWhiteSpace(sensorValue.CabinetMac))
        {
            _activityTracker.MarkCabinetSeen(sensorValue.CabinetMac, sensorValue.ReceivedAt);
            await MarkCabinetOnlineAsync(sensorValue.CabinetMac);
        }

        await MarkWeightOnlineAsync(sensorValue.SensorId);
    }

    private async Task HandleCabinetInfoAsync(string payload)
    {
        var cabinetInfo = TryParseCabinetInfo(payload);
        if (cabinetInfo == null || string.IsNullOrWhiteSpace(cabinetInfo.Mac))
        {
            return;
        }

        _activityTracker.MarkCabinetSeen(cabinetInfo.Mac);

        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var existing = await context.SendedMacAndIps.FirstOrDefaultAsync(x => x.Mac == cabinetInfo.Mac);
        if (existing == null)
        {
            context.SendedMacAndIps.Add(cabinetInfo);
        }
        else
        {
            existing.Ip = cabinetInfo.Ip;
            existing.Name = cabinetInfo.Name;
            existing.DeviceType = cabinetInfo.DeviceType;
            existing.FirmwareVersion = cabinetInfo.FirmwareVersion;
            existing.SentAt = DateTime.Now;
        }

        await context.SaveChangesAsync();

        await MarkCabinetOnlineAsync(cabinetInfo.Mac);
    }

    private async Task MarkCabinetOnlineAsync(string cabinetMac)
    {
        using var scope = _scopeFactory.CreateScope();
        var connectStateService = scope.ServiceProvider.GetRequiredService<IConnectStateService>();
        await connectStateService.MarkCabinetOnlineByMacAsync(cabinetMac);
    }

    private async Task MarkWeightOnlineAsync(string sensorId)
    {
        using var scope = _scopeFactory.CreateScope();
        var connectStateService = scope.ServiceProvider.GetRequiredService<IConnectStateService>();
        await connectStateService.MarkWeightOnlineBySensorIdAsync(sensorId);
    }

    private static bool TryParseSensorValue(
        string payload,
        string? cabinetMacFromTopic,
        out SensorValueChange sensorValue)
    {
        sensorValue = new SensorValueChange();

        try
        {
            using var doc = JsonDocument.Parse(payload);
            var root = doc.RootElement;

            var sensorId = NormalizeMacOrNull(GetString(root, "sensorid") ?? GetString(root, "sensorId"));
            if (string.IsNullOrWhiteSpace(sensorId))
            {
                return false;
            }

            var total = GetInt(root, "total");
            var totalWeight = GetDecimal(root, "totalweight") ?? GetDecimal(root, "totalWeight") ?? 0m;

            var cabinetMac = NormalizeMacOrNull(GetString(root, "cabinetMac")) ?? NormalizeMacOrNull(cabinetMacFromTopic);

            sensorValue = new SensorValueChange
            {
                SensorId = sensorId,
                Total = total,
                TotalWeight = totalWeight,
                CabinetMac = cabinetMac,
                ReceivedAt = DateTime.Now
            };

            return true;
        }
        catch
        {
            return false;
        }
    }

    private static SendedMacAndIp? TryParseCabinetInfo(string payload)
    {
        // 兼容旧项目协议：
        // - topic=cabinetInfo: { cabinetMac, cabinetIp, brocastMac }
        // - meshMsg/from/* msgType=cabinetInfo: { cabinetMac, cabinetIp, cabinetName }
        // - 以及一些变体：nodeIp/nodeMac 等
        try
        {
            using var doc = JsonDocument.Parse(payload);
            var root = doc.RootElement;

            var mac = NormalizeMacOrNull(
                GetString(root, "cabinetMac")
                ?? GetString(root, "nodeMac")
                ?? GetString(root, "mac"));

            if (string.IsNullOrWhiteSpace(mac))
            {
                return null;
            }

            var ip = GetString(root, "cabinetIp")
                     ?? GetString(root, "nodeIp")
                     ?? GetString(root, "ip");

            var name = GetString(root, "cabinetName")
                       ?? GetString(root, "name");

            var deviceType = GetInt(root, "deviceType");
            if (deviceType == 0)
            {
                deviceType = GetInt(root, "sdType");
            }

            var firmwareVersion = GetString(root, "firmwareVersion")
                                 ?? GetString(root, "oldOTAVersion");

            return new SendedMacAndIp
            {
                Mac = mac,
                Ip = ip,
                Name = name,
                DeviceType = deviceType,
                FirmwareVersion = firmwareVersion,
                SentAt = DateTime.Now
            };
        }
        catch
        {
            return null;
        }
    }

    private static string? NormalizeMacOrNull(string? rawValue)
    {
        if (!TextRules.TryNormalizeMac(rawValue, out var normalized))
        {
            return null;
        }

        return normalized;
    }

    private static string? GetString(JsonElement element, string name)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (property.NameEquals(name) || property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return property.Value.ValueKind == JsonValueKind.String
                    ? property.Value.GetString()
                    : property.Value.ToString();
            }
        }

        return null;
    }

    private static int GetInt(JsonElement element, string name)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (property.NameEquals(name) || property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                if (property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetInt32(out var value))
                {
                    return value;
                }

                if (property.Value.ValueKind == JsonValueKind.String
                    && int.TryParse(property.Value.GetString(), out value))
                {
                    return value;
                }
            }
        }

        return 0;
    }

    private static decimal? GetDecimal(JsonElement element, string name)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (property.NameEquals(name) || property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                if (property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetDecimal(out var value))
                {
                    return value;
                }

                if (property.Value.ValueKind == JsonValueKind.String
                    && decimal.TryParse(property.Value.GetString(), out value))
                {
                    return value;
                }
            }
        }

        return null;
    }

    private sealed class CabinetInfoPayload
    {
        public string? CabinetMac { get; set; }
        public string? CabinetIp { get; set; }
        public string? Name { get; set; }
        public int DeviceType { get; set; }
        public string? FirmwareVersion { get; set; }
    }
}
