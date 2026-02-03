using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LowValueCabinet.Infrastructure.Services;

/// <summary>
/// 连接状态服务实现
/// </summary>
public class ConnectStateService : IConnectStateService
{
    private readonly AppDbContext _context;
    private readonly ILogger<ConnectStateService> _logger;
    private readonly IDeviceControlService _deviceControlService;

    // 状态常量
    public const string StateNormal = "正常";
    public const string StateAbnormal = "异常";
    public const string StateChecking = "正在检测";

    public ConnectStateService(
        AppDbContext context,
        ILogger<ConnectStateService> logger,
        IDeviceControlService deviceControlService)
    {
        _context = context;
        _logger = logger;
        _deviceControlService = deviceControlService;
    }

    public async Task<Result<ConnectStateCheckResult>> RunCheckOnceAsync()
    {
        _logger.LogInformation("开始连接状态检测...");

        var result = new ConnectStateCheckResult
        {
            CheckTime = DateTime.Now
        };

        try
        {
            // 1. 标记所有设备为"正在检测"
            await MarkAllAsCheckingAsync();

            // 2. 主动发起探测：广播查询货柜 + 查询货位列表
            await _deviceControlService.BroadcastDiscoverCabinetsAsync();

            var cabinetMacs = await _context.Cabinets
                .Where(c => !string.IsNullOrEmpty(c.SdCode))
                .Select(c => c.SdCode!)
                .ToListAsync();

            foreach (var cabinetMac in cabinetMacs)
            {
                await _deviceControlService.RequestWeightListAsync(cabinetMac);
            }

            // 3. 等待一段时间收集设备回包（由 MQTT 回调更新状态）
            await Task.Delay(TimeSpan.FromSeconds(30));

            // 4. 统计结果
            var cabinets = await _context.Cabinets.ToListAsync();
            result.TotalCabinets = cabinets.Count;
            result.OnlineCabinets = cabinets.Count(c => c.Desc == StateNormal);
            result.OfflineCabinets = cabinets.Count(c => c.Desc == StateAbnormal || c.Desc == StateChecking);

            var weights = await _context.Weights.ToListAsync();
            result.TotalWeights = weights.Count;
            result.OnlineWeights = weights.Count(w => w.Desc == StateNormal);
            result.OfflineWeights = weights.Count(w => w.Desc == StateAbnormal || w.Desc == StateChecking);

            // 5. 将仍处于"正在检测"状态的设备标记为"异常"
            await MarkCheckingAsAbnormalAsync();

            _logger.LogInformation(
                "连接状态检测完成: 货柜 {OnlineCabinets}/{TotalCabinets} 在线，货位 {OnlineWeights}/{TotalWeights} 在线",
                result.OnlineCabinets, result.TotalCabinets,
                result.OnlineWeights, result.TotalWeights);

            return Result.Success(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "连接状态检测失败");
            return Result.Failure<ConnectStateCheckResult>($"检测失败: {ex.Message}");
        }
    }

    public async Task<IEnumerable<CabinetConnectState>> GetCabinetStatesAsync()
    {
        var cabinets = await _context.Cabinets
            .Include(c => c.CabinetGroup)
            .ToListAsync();

        return cabinets.Select(c => new CabinetConnectState
        {
            CabinetId = c.Id,
            CabinetName = c.Name,
            CabinetGroupName = c.CabinetGroup?.Name,
            SdCode = c.SdCode,
            State = c.Desc ?? StateNormal,
            LastCheckTime = c.UpdatedAt
        });
    }

    public async Task<IEnumerable<WeightConnectState>> GetWeightStatesAsync()
    {
        var weights = await _context.Weights
            .Include(w => w.Cabinet)
            .ToListAsync();

        return weights.Select(w => new WeightConnectState
        {
            WeightId = w.Id,
            WeightName = w.Name,
            CabinetName = w.Cabinet?.Name,
            SensorId = w.SensorId,
            State = w.Desc ?? StateNormal,
            LastCheckTime = w.UpdatedAt
        });
    }

    public async Task<IEnumerable<CabinetConnectState>> GetAbnormalCabinetsAsync()
    {
        var cabinets = await _context.Cabinets
            .Include(c => c.CabinetGroup)
            .Where(c => c.Desc == StateAbnormal)
            .ToListAsync();

        return cabinets.Select(c => new CabinetConnectState
        {
            CabinetId = c.Id,
            CabinetName = c.Name,
            CabinetGroupName = c.CabinetGroup?.Name,
            SdCode = c.SdCode,
            State = c.Desc ?? StateAbnormal,
            LastCheckTime = c.UpdatedAt
        });
    }

    public async Task<IEnumerable<WeightConnectState>> GetAbnormalWeightsAsync()
    {
        var weights = await _context.Weights
            .Include(w => w.Cabinet)
            .Where(w => w.Desc == StateAbnormal)
            .ToListAsync();

        return weights.Select(w => new WeightConnectState
        {
            WeightId = w.Id,
            WeightName = w.Name,
            CabinetName = w.Cabinet?.Name,
            SensorId = w.SensorId,
            State = w.Desc ?? StateAbnormal,
            LastCheckTime = w.UpdatedAt
        });
    }

    public async Task<Result> UpdateCabinetStateAsync(int cabinetId, string state)
    {
        var cabinet = await _context.Cabinets.FindAsync(cabinetId);
        if (cabinet == null)
            return Result.Failure("货柜不存在");

        cabinet.Desc = state;
        cabinet.UpdatedAt = DateTime.Now;
        await _context.SaveChangesAsync();

        return Result.Success();
    }

    public async Task<Result> UpdateWeightStateAsync(int weightId, string state)
    {
        var weight = await _context.Weights.FindAsync(weightId);
        if (weight == null)
            return Result.Failure("货位不存在");

        weight.Desc = state;
        weight.UpdatedAt = DateTime.Now;
        await _context.SaveChangesAsync();

        return Result.Success();
    }

    public async Task<Result> MarkCabinetOnlineByMacAsync(string cabinetMac)
    {
        if (string.IsNullOrWhiteSpace(cabinetMac))
            return Result.Failure("货柜 MAC 为空");

        var cabinet = await _context.Cabinets
            .FirstOrDefaultAsync(c => c.SdCode == cabinetMac || c.BroadcastMac == cabinetMac);

        if (cabinet == null)
            return Result.Failure("货柜不存在");

        if (cabinet.Desc != StateNormal)
        {
            cabinet.Desc = StateNormal;
            cabinet.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();
        }

        return Result.Success();
    }

    public async Task<Result> MarkWeightOnlineBySensorIdAsync(string sensorId)
    {
        if (string.IsNullOrWhiteSpace(sensorId))
            return Result.Failure("传感器 ID 为空");

        var weight = await _context.Weights.FirstOrDefaultAsync(w => w.SensorId == sensorId);
        if (weight == null)
            return Result.Failure("货位不存在");

        if (weight.Desc != StateNormal)
        {
            weight.Desc = StateNormal;
            weight.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();
        }

        return Result.Success();
    }

    /// <summary>
    /// 标记所有设备为"正在检测"
    /// </summary>
    private async Task MarkAllAsCheckingAsync()
    {
        await _context.Cabinets
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Desc, StateChecking));

        await _context.Weights
            .ExecuteUpdateAsync(s => s.SetProperty(w => w.Desc, StateChecking));
    }

    /// <summary>
    /// 将仍处于"正在检测"状态的设备标记为"异常"
    /// </summary>
    private async Task MarkCheckingAsAbnormalAsync()
    {
        await _context.Cabinets
            .Where(c => c.Desc == StateChecking)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Desc, StateAbnormal));

        await _context.Weights
            .Where(w => w.Desc == StateChecking)
            .ExecuteUpdateAsync(s => s.SetProperty(w => w.Desc, StateAbnormal));
    }
}
