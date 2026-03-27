using LowValueCabinet.Application.Common;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Inventory;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LowValueCabinet.Infrastructure.Services;

/// <summary>
/// 库存更新用例实现（唯一入口）
/// </summary>
public class InventoryUpdateUseCase : IInventoryUpdateUseCase
{
    private readonly AppDbContext _context;
    private readonly ILogger<InventoryUpdateUseCase> _logger;
    private readonly IMonitoringPoolService _monitoringPoolService;
    private readonly IMonitoringStateMachineService _monitoringStateMachineService;
    private readonly IReplenishDetector _replenishDetector;

    public InventoryUpdateUseCase(
        AppDbContext context,
        ILogger<InventoryUpdateUseCase> logger,
        IMonitoringPoolService monitoringPoolService,
        IMonitoringStateMachineService monitoringStateMachineService,
        IReplenishDetector replenishDetector)
    {
        _context = context;
        _logger = logger;
        _monitoringPoolService = monitoringPoolService;
        _monitoringStateMachineService = monitoringStateMachineService;
        _replenishDetector = replenishDetector;
    }

    public async Task<Result> HandleSensorSnapshotAsync(SensorValueChange sensorValue)
    {
        if (string.IsNullOrEmpty(sensorValue.SensorId))
        {
            return Result.Failure("传感器 ID 不能为空");
        }

        if (!TextRules.TryNormalizeMac(sensorValue.SensorId, out var normalizedSensorId)
            || string.IsNullOrWhiteSpace(normalizedSensorId))
        {
            return Result.Failure("传感器 ID 格式无效");
        }

        sensorValue.SensorId = normalizedSensorId;
        var sensorId = normalizedSensorId;

        var weight = await _context.Weights
            .Include(w => w.Cabinet)
                .ThenInclude(c => c!.CabinetGroup)
            .FirstOrDefaultAsync(w => w.SensorId == sensorId);

        if (weight == null)
        {
            _logger.LogWarning("未找到传感器 {SensorId} 对应的货位", sensorId);
            return Result.Failure($"未找到传感器 {sensorId} 对应的货位");
        }

        // 数量未变化：不驱动库存业务（重量漂移监控后续再接入）
        if (weight.Total == sensorValue.Total)
        {
            _logger.LogDebug("传感器 {SensorId} 数量未变化，忽略", sensorId);
            return Result.Success();
        }

        var previousTotal = weight.Total;
        var changeAmount = sensorValue.Total - previousTotal;

        await RecordNumChangeAsync(weight, sensorValue, changeAmount);

        // 更新货位数量
        weight.TotalWeight = sensorValue.TotalWeight;
        weight.Total = sensorValue.Total;
        weight.Desc = "正常";
        weight.UpdatedAt = DateTime.Now;
        if (weight.Cabinet != null && weight.Cabinet.Desc != "正常")
        {
            weight.Cabinet.Desc = "正常";
            weight.Cabinet.UpdatedAt = DateTime.Now;
        }

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "货位 {WeightName} 数量更新: {PreviousTotal} -> {NewTotal} (变化: {Change})",
            weight.Name, previousTotal, sensorValue.Total, changeAmount);

        // 监控：以“货架组 + 商品编码”粒度更新
        if (!SubCodeRules.IsEmpty(weight.SubCode) && weight.Cabinet?.CabinetGroupId > 0)
        {
            var cabinetGroupId = weight.Cabinet.CabinetGroupId;

            var ensureResult = await _monitoringPoolService.EnsureMonitoringItemAsync(cabinetGroupId, weight.SubCode!);
            if (!ensureResult.IsSuccess)
            {
                _logger.LogWarning(
                    "确保监控项失败: CabinetGroupId={CabinetGroupId}, SubCode={SubCode}, Error={Error}",
                    cabinetGroupId, weight.SubCode, ensureResult.ErrorMessage);
            }

            var totalInGroup = await _context.Weights
                .Where(w => w.Cabinet != null
                    && w.Cabinet.CabinetGroupId == cabinetGroupId
                    && w.SubCode == weight.SubCode
                    && w.State)
                .SumAsync(w => w.Total);

            var smResult = await _monitoringStateMachineService.OnInventoryChangedAsync(cabinetGroupId, weight.SubCode!, totalInGroup);
            if (!smResult.IsSuccess)
            {
                _logger.LogWarning(
                    "监控状态机处理库存变化失败: CabinetGroupId={CabinetGroupId}, SubCode={SubCode}, Error={Error}",
                    cabinetGroupId, weight.SubCode, smResult.ErrorMessage);
            }
        }

        // 补货检测：仅在“库存增加”时调度；完成判定由 ReplenishDetector 统一处理
        if (changeAmount > 0 && weight.Cabinet?.CabinetGroupId != null && !SubCodeRules.IsEmpty(weight.SubCode))
        {
            _replenishDetector.ScheduleReplenishCheck(weight.Cabinet.CabinetGroupId, weight.SubCode!);
        }

        return Result.Success();
    }

    private async Task RecordNumChangeAsync(Weight weight, SensorValueChange sensorValue, int changeAmount)
    {
        if (SubCodeRules.IsEmpty(weight.SubCode))
        {
            return;
        }

        var goods = await _context.Goods.FirstOrDefaultAsync(g => g.SubCode == weight.SubCode);

        var record = new RecordWeightGoodsNum
        {
            CabinetName = weight.Cabinet?.Name,
            WeightName = weight.Name,
            SubCode = weight.SubCode,
            GoodsName = goods?.Name,
            CurrentNum = sensorValue.Total,
            ChangeNum = changeAmount,
            Specification = goods?.Spec,
            Manufacturer = goods?.Manufacturer,
            SensorId = sensorValue.SensorId,
            RecordTime = DateTime.Now
        };

        _context.RecordWeightGoodsNums.Add(record);
    }
}
