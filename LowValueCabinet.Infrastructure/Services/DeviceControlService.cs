using System.Text.Json;
using System.Text.Json.Serialization;
using LowValueCabinet.Application.Common;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Inventory;
using LowValueCabinet.Domain.Models.Device;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LowValueCabinet.Infrastructure.Services;

/// <summary>
/// 设备控制服务实现
/// </summary>
public class DeviceControlService : IDeviceControlService
{
    private readonly AppDbContext _context;
    private readonly ILogger<DeviceControlService> _logger;
    private readonly IMqttService _mqttService;
    private readonly ICentralMqttClient _centralMqttClient;
    private readonly IRouteCacheService _routeCache;
    private readonly ILocalOwnershipCache _ownershipCache;
    private string? _cachedLocalNodeId;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public DeviceControlService(
        AppDbContext context,
        ILogger<DeviceControlService> logger,
        IMqttService mqttService,
        ICentralMqttClient centralMqttClient,
        IRouteCacheService routeCache,
        ILocalOwnershipCache ownershipCache)
    {
        _context = context;
        _logger = logger;
        _mqttService = mqttService;
        _centralMqttClient = centralMqttClient;
        _routeCache = routeCache;
        _ownershipCache = ownershipCache;
    }

    private async Task<Result> PublishToCabinetAsync(string cabinetMac, string topic, string payload)
    {
        // 未启用中央路由，或中央未连接：直接走本地 broker（保持旧协议行为）
        if (!_centralMqttClient.IsEnabled || !_centralMqttClient.IsConnected)
        {
            return await _mqttService.PublishAsync(topic, payload);
        }

        // 先做本地判断：本机拥有 & 当前实际在线节点也是本机 -> 直接本地下发
        var isLocalOwner = _ownershipCache.IsCabinetLocal(cabinetMac);
        if (isLocalOwner)
        {
            var localNodeId = await GetLocalNodeIdAsync();
            var actualNodeId = await _routeCache.GetCabinetActualHostAsync(cabinetMac);

            // 有明确“实际在线节点”且不在本机，则走中央转发；否则本地下发
            if (!string.IsNullOrWhiteSpace(actualNodeId)
                && !string.IsNullOrWhiteSpace(localNodeId)
                && !string.Equals(actualNodeId, localNodeId, StringComparison.OrdinalIgnoreCase))
            {
                await _centralMqttClient.PublishDownstreamRequestAsync(cabinetMac, topic, payload);
                _logger.LogDebug(
                    "下行消息已通过中央路由（ActualNodeId={Actual}）: {CabinetMac}, topic: {Topic}",
                    actualNodeId, cabinetMac, topic);
                return Result.Success();
            }

            return await _mqttService.PublishAsync(topic, payload);
        }

        // 非本机拥有：通过中央路由请求转发到实际在线/归属节点
        await _centralMqttClient.PublishDownstreamRequestAsync(cabinetMac, topic, payload);
        _logger.LogDebug("下行消息已通过中央路由请求: {CabinetMac}, topic: {Topic}", cabinetMac, topic);
        return Result.Success();
    }

    private async Task<string?> GetLocalNodeIdAsync()
    {
        if (_cachedLocalNodeId != null)
            return _cachedLocalNodeId;

        var settings = await _context.MqttSettings.AsNoTracking().FirstOrDefaultAsync();
        _cachedLocalNodeId = NodeIdentityHelper.GetNodeIdFromLocalIpv4(settings?.LocalHostIp);
        return _cachedLocalNodeId;
    }

    // ========================================
    // 设备发现
    // ========================================

    public async Task<Result> BroadcastDiscoverCabinetsAsync()
    {
        var command = new
        {
            msgType = "getCabinetInfo",
            cabinetMac = "broadcast"
        };

        var payload = JsonSerializer.Serialize(command, JsonOptions);

        // 发送到广播主题（标准 JSON）
        var result = await _mqttService.PublishAsync("meshMsg/to/broadcast", payload);

        if (result.IsSuccess)
        {
            _logger.LogInformation("广播发现货柜命令已发送");
            return Result.Success();
        }

        return Result.Failure("广播发现货柜命令发送失败");
    }

    public async Task<Result> BroadcastDiscoverCabinetsCompatAsync()
    {
        // 兼容发现仅发送 TopCommand（与 Mesh 发现完全区分）
        var topResult = await _mqttService.PublishAsync("topCommand", "{'command':'getCabinetInfo'}");

        if (topResult.IsSuccess)
        {
            _logger.LogInformation("兼容发现货柜命令已发送: TopCommand=true");
            return Result.Success();
        }

        return Result.Failure($"兼容发现失败（TopCommand: {topResult.ErrorMessage ?? "发送失败"}）");
    }

    public async Task<List<DiscoveredDevice>> GetDiscoveredDevicesAsync()
    {
        var devices = await _context.SendedMacAndIps
            .OrderByDescending(d => d.SentAt)
            .ToListAsync();

        var usedMacs = await _context.Cabinets
            .Where(c => !string.IsNullOrEmpty(c.SdCode))
            .Select(c => c.SdCode)
            .ToListAsync();

        var usedMacSet = usedMacs
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return devices.Select(d => new DiscoveredDevice
        {
            Id = d.Id,
            Mac = d.Mac ?? string.Empty,
            Ip = d.Ip,
            Name = d.Name,
            DeviceType = d.DeviceType,
            FirmwareVersion = d.FirmwareVersion,
            DiscoveredAt = d.SentAt,
            IsUsed = usedMacSet.Contains(d.Mac ?? string.Empty)
        }).ToList();
    }

    public async Task<Result> ClearDiscoveredDevicesAsync()
    {
        var devices = await _context.SendedMacAndIps.ToListAsync();
        _context.SendedMacAndIps.RemoveRange(devices);
        await _context.SaveChangesAsync();

        _logger.LogInformation("已清空发现的设备列表，共 {Count} 条", devices.Count);
        return Result.Success();
    }

    public async Task<Result> RequestWeightListAsync(string cabinetMac)
    {
        var command = new
        {
            msgType = "GetWeightList",
            cabinetMac = cabinetMac,
            sensorid = "broadcast"
        };

        var payload = JsonSerializer.Serialize(command, JsonOptions);
        var topic = $"meshMsg/to/{cabinetMac}";

        var result = await PublishToCabinetAsync(cabinetMac, topic, payload);

        if (result.IsSuccess)
        {
            _logger.LogInformation("获取货位列表命令已发送: {CabinetMac}", cabinetMac);
            return Result.Success();
        }

        return Result.Failure("获取货位列表命令发送失败");
    }

    public async Task<List<DiscoveredWeight>> GetDiscoveredWeightsAsync(string cabinetMac)
    {
        var sensors = await _context.NeighborSensors
            .Where(s => s.CabinetMac == cabinetMac)
            .OrderByDescending(s => s.DiscoveredAt)
            .ToListAsync();

        // 获取已使用的传感器 ID
        var cabinet = await _context.Cabinets
            .Include(c => c.Weights)
            .FirstOrDefaultAsync(c => c.SdCode == cabinetMac);

        var usedSensorIdSet = (cabinet?.Weights
            .Where(w => !string.IsNullOrWhiteSpace(w.SensorId))
            .Select(w => w.SensorId!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase))
            ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        return sensors.Select(s => new DiscoveredWeight
        {
            Id = s.Id,
            CabinetMac = s.CabinetMac ?? string.Empty,
            SensorId = s.SensorId ?? string.Empty,
            Name = s.Name,
            SubCode = s.SubCode,
            FirmwareVersion = s.FirmwareVersion,
            DiscoveredAt = s.DiscoveredAt,
            IsUsed = usedSensorIdSet.Contains(s.SensorId ?? string.Empty)
        }).ToList();
    }

    public async Task<Result> ClearDiscoveredWeightsAsync(string? cabinetMac = null)
    {
        IQueryable<Domain.Entities.Device.NeighborSensor> query = _context.NeighborSensors;

        if (!string.IsNullOrEmpty(cabinetMac))
            query = query.Where(s => s.CabinetMac == cabinetMac);

        var sensors = await query.ToListAsync();
        _context.NeighborSensors.RemoveRange(sensors);
        await _context.SaveChangesAsync();

        _logger.LogInformation("已清空发现的货位列表，共 {Count} 条", sensors.Count);
        return Result.Success();
    }

    // ========================================
    // 货位信息下发
    // ========================================

    public async Task<Result> SendWeightBindingAsync(Weight weight, Goods goods)
    {
        var cabinet = await _context.Cabinets.FindAsync(weight.CabinetId);
        if (cabinet == null || string.IsNullOrEmpty(cabinet.SdCode))
        {
            return Result.Failure("货柜不存在或货柜地址为空");
        }

        var command = new WeightInfoCommand
        {
            MsgType = "setWeightInfo",
            SubCode = weight.SubCode,
            Name = goods.Name,
            Type = goods.Spec,
            Offset = weight.Offset,
            Scale = weight.Scale,
            UnitWeight = weight.UnitWeight,
            SensorId = weight.SensorId,
            WarnLimit = weight.WarnLimit,
            SensorThreshold = weight.SensorThreshold,
            BroadcastAddress = cabinet.BroadcastMac,
            WeightName = weight.Name,
            Page = weight.ShowScreen,
            CabinetMac = cabinet.SdCode
        };

        var payload = JsonSerializer.Serialize(command, JsonOptions);
        var cabinetMac = cabinet.SdCode;

        var result1 = await PublishToCabinetAsync(cabinetMac, $"weightInfoValue/{cabinetMac}", payload);
        var result2 = await PublishToCabinetAsync(cabinetMac, $"meshMsg/to/{cabinetMac}", payload);

        if (result1.IsSuccess || result2.IsSuccess)
        {
            _logger.LogInformation(
                "货位信息下发成功: {WeightName} -> {SubCode}",
                weight.Name, weight.SubCode);
            return Result.Success();
        }

        return Result.Failure("货位信息下发失败");
    }

    public async Task<Result> SendWeightClearAsync(Weight weight)
    {
        var cabinet = await _context.Cabinets.FindAsync(weight.CabinetId);
        if (cabinet == null || string.IsNullOrEmpty(cabinet.SdCode))
        {
            return Result.Failure("货柜不存在或货柜地址为空");
        }

        var command = new WeightInfoCommand
        {
            MsgType = "setWeightInfo",
            SubCode = "000-000",
            Name = "",
            Type = "",
            SensorId = weight.SensorId,
            CabinetMac = cabinet.SdCode
        };

        var payload = JsonSerializer.Serialize(command, JsonOptions);
        var cabinetMac = cabinet.SdCode;

        var result = await PublishToCabinetAsync(cabinetMac, $"weightInfoValue/{cabinetMac}", payload);
        await PublishToCabinetAsync(cabinetMac, $"meshMsg/to/{cabinetMac}", payload);

        if (result.IsSuccess)
        {
            _logger.LogInformation("货位清空信息下发成功: {WeightName}", weight.Name);
        }

        return result;
    }

    public async Task<Result> SendAllWeightBindingsAsync(int cabinetId)
    {
        var cabinet = await _context.Cabinets
            .Include(c => c.Weights)
            .FirstOrDefaultAsync(c => c.Id == cabinetId);

        if (cabinet == null)
        {
            return Result.Failure("货柜不存在");
        }

        var successCount = 0;
        var failCount = 0;

        foreach (var weight in cabinet.Weights)
        {
            if (SubCodeRules.IsEmpty(weight.SubCode))
            {
                continue;
            }

            var goods = await _context.Goods.FirstOrDefaultAsync(g => g.SubCode == weight.SubCode);
            if (goods == null)
            {
                failCount++;
                continue;
            }

            var result = await SendWeightBindingAsync(weight, goods);
            if (result.IsSuccess)
            {
                successCount++;
            }
            else
            {
                failCount++;
            }

            // 间隔发送，避免拥堵
            await Task.Delay(200);
        }

        _logger.LogInformation(
            "批量下发货位信息完成: 成功 {SuccessCount}，失败 {FailCount}",
            successCount, failCount);

        return Result.Success();
    }

    // ========================================
    // 显示画面切换
    // ========================================

    public async Task<Result> SetCabinetScreenAsync(int cabinetId, int screenPage)
    {
        if (!IsSupportedScreenPage(screenPage))
        {
            return Result.Failure("显示界面只支持 0（常规显示界面）和 1（参数显示界面）");
        }

        var cabinet = await _context.Cabinets.FindAsync(cabinetId);
        if (cabinet == null)
        {
            return Result.Failure("货柜不存在");
        }

        if (string.IsNullOrWhiteSpace(cabinet.SdCode))
        {
            return Result.Failure("货柜地址为空，无法切换显示画面");
        }

        var cabinetMac = cabinet.SdCode;
        var payload = CreateScreenSwitchPayload(cabinetMac, "broadcast", screenPage);
        var result = await PublishToCabinetAsync(cabinetMac, $"meshMsg/to/{cabinetMac}", payload);

        if (!result.IsSuccess)
        {
            return Result.Failure(result.ErrorMessage ?? "整柜显示画面切换失败");
        }

        _logger.LogInformation(
            "整柜显示画面切换成功: {CabinetMac} -> {ScreenName}",
            cabinetMac, GetScreenPageName(screenPage));

        return Result.Success();
    }

    public async Task<Result> SetWeightScreenAsync(int weightId, int screenPage)
    {
        if (!IsSupportedScreenPage(screenPage))
        {
            return Result.Failure("显示界面只支持 0（常规显示界面）和 1（参数显示界面）");
        }

        var weight = await _context.Weights
            .Include(w => w.Cabinet)
            .FirstOrDefaultAsync(w => w.Id == weightId);

        if (weight == null)
        {
            return Result.Failure("货位不存在");
        }

        if (weight.Cabinet == null || string.IsNullOrWhiteSpace(weight.Cabinet.SdCode))
        {
            return Result.Failure("货柜地址为空，无法切换显示画面");
        }

        if (string.IsNullOrWhiteSpace(weight.SensorId))
        {
            return Result.Failure("货位传感器地址为空，无法切换显示画面");
        }

        var cabinetMac = weight.Cabinet.SdCode;
        var payload = CreateScreenSwitchPayload(cabinetMac, weight.SensorId, screenPage);

        var result1 = await PublishToCabinetAsync(cabinetMac, $"weightInfoValue/{cabinetMac}", payload);
        var result2 = await PublishToCabinetAsync(cabinetMac, $"meshMsg/to/{cabinetMac}", payload);

        if (!result1.IsSuccess && !result2.IsSuccess)
        {
            return Result.Failure(result2.ErrorMessage ?? result1.ErrorMessage ?? "货位显示画面切换失败");
        }

        weight.ShowScreen = screenPage;
        weight.UpdatedAt = DateTime.Now;
        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "货位显示画面切换成功: {CabinetMac}/{SensorId} -> {ScreenName}",
            cabinetMac, weight.SensorId, GetScreenPageName(screenPage));

        return Result.Success();
    }

    // ========================================
    // 背光控制
    // ========================================

    public async Task<Result> SetBackLightAsync(string cabinetMac, bool lightOn)
    {
        var command = new BackLightCommand
        {
            CabinetMac = cabinetMac,
            BackLightMode = lightOn
        };

        var payload = JsonSerializer.Serialize(command, JsonOptions) + "\r\n";
        var topic = $"meshMsg/to/{cabinetMac}";

        await PublishToCabinetAsync(cabinetMac, topic, payload);
        await Task.Delay(500);
        var result = await PublishToCabinetAsync(cabinetMac, topic, payload);

        if (result.IsSuccess)
        {
            _logger.LogInformation(
                "背光控制成功: {CabinetMac} -> {LightOn}",
                cabinetMac, lightOn ? "开" : "关");
        }

        return result;
    }

    public async Task<Result> SetAllBackLightAsync(bool lightOn)
    {
        var cabinets = await _context.Cabinets
            .Where(c => !string.IsNullOrEmpty(c.SdCode))
            .ToListAsync();

        var successCount = 0;

        foreach (var cabinet in cabinets)
        {
            var result = await SetBackLightAsync(cabinet.SdCode!, lightOn);
            if (result.IsSuccess)
            {
                successCount++;
            }

            await Task.Delay(200);
        }

        _logger.LogInformation(
            "批量背光控制完成: {SuccessCount}/{TotalCount} -> {LightOn}",
            successCount, cabinets.Count, lightOn ? "开" : "关");

        return Result.Success();
    }

    // ========================================
    // 货柜重启
    // ========================================

    public async Task<Result> RebootCabinetAsync(string cabinetMac)
    {
        var command1 = new RebootCommand
        {
            MsgType = "meshNodeReboot",
            CabinetMac = cabinetMac,
            SensorId = "broadcast"
        };
        var payload1 = JsonSerializer.Serialize(command1, JsonOptions);
        await PublishToCabinetAsync(cabinetMac, $"meshMsg/to/{cabinetMac}", payload1);

        await Task.Delay(500);

        var command2 = new RebootCommand
        {
            MsgType = "sUartGateNodeReboot",
            CabinetMac = cabinetMac,
            SensorId = "broadcast"
        };
        var payload2 = JsonSerializer.Serialize(command2, JsonOptions);
        var result = await PublishToCabinetAsync(cabinetMac, $"meshMsg/to/{cabinetMac}", payload2);

        if (result.IsSuccess)
        {
            _logger.LogInformation("货柜重启命令已发送: {CabinetMac}", cabinetMac);
        }

        return result;
    }

    public async Task<Result> RebootAllCabinetsAsync()
    {
        var cabinets = await _context.Cabinets
            .Where(c => !string.IsNullOrEmpty(c.SdCode))
            .ToListAsync();

        var successCount = 0;

        foreach (var cabinet in cabinets)
        {
            var result = await RebootCabinetAsync(cabinet.SdCode!);
            if (result.IsSuccess)
            {
                successCount++;
            }

            await Task.Delay(500);
        }

        _logger.LogInformation(
            "批量重启货柜完成: {SuccessCount}/{TotalCount}",
            successCount, cabinets.Count);

        return Result.Success();
    }

    public async Task<Result> RebootWeightAsync(string cabinetMac, string sensorId)
    {
        var command = new RebootCommand
        {
            MsgType = "meshNodeReboot",
            CabinetMac = cabinetMac,
            SensorId = sensorId
        };

        var payload = JsonSerializer.Serialize(command, JsonOptions);
        var result = await PublishToCabinetAsync(cabinetMac, $"meshMsg/to/{cabinetMac}", payload);

        if (result.IsSuccess)
        {
            _logger.LogInformation(
                "货位重启命令已发送: {CabinetMac}/{SensorId}",
                cabinetMac, sensorId);
        }

        return result;
    }

    private static bool IsSupportedScreenPage(int screenPage)
    {
        return screenPage is 0 or 1;
    }

    private static string GetScreenPageName(int screenPage)
    {
        return screenPage == 1 ? "参数显示界面" : "常规显示界面";
    }

    private static string CreateScreenSwitchPayload(string cabinetMac, string sensorId, int screenPage)
    {
        var command = new ScreenSwitchCommand
        {
            CabinetMac = cabinetMac,
            SensorId = sensorId,
            Page = screenPage
        };

        return JsonSerializer.Serialize(command, JsonOptions);
    }
}
