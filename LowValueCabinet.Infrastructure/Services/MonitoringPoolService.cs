using LowValueCabinet.Application.Common;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Monitoring;
using LowValueCabinet.Domain.Enums;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LowValueCabinet.Infrastructure.Services;

/// <summary>
/// 监控池服务实现
/// </summary>
public class MonitoringPoolService : IMonitoringPoolService
{
    private readonly AppDbContext _context;
    private readonly ILogger<MonitoringPoolService> _logger;

    // 默认预警线（当商品没有配置时使用）
    private const int DefaultWarningLine = 10;
    private const int DefaultSevereShortageLine = 5;

    public MonitoringPoolService(AppDbContext context, ILogger<MonitoringPoolService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<Result<MonitoringItem>> EnsureMonitoringItemAsync(int cabinetGroupId, string subCode)
    {
        if (SubCodeRules.IsEmpty(subCode))
            return Result.Failure<MonitoringItem>("无效的商品编码");

        // 检查是否已存在
        var existingItem = await _context.MonitoringItems
            .FirstOrDefaultAsync(m => m.CabinetGroupId == cabinetGroupId && m.SubCode == subCode);

        if (existingItem != null)
        {
            // 如果已存在但不在池中，重新激活
            if (!existingItem.IsInPool)
            {
                existingItem.IsInPool = true;
                existingItem.EnterPoolAt = DateTime.Now;
                existingItem.ExitPoolAt = null;
                existingItem.UpdatedAt = DateTime.Now;
                await _context.SaveChangesAsync();

                _logger.LogInformation(
                    "监控项重新入池: CabinetGroupId={CabinetGroupId}, SubCode={SubCode}",
                    cabinetGroupId, subCode);
            }
            return Result.Success(existingItem);
        }

        // 获取商品信息以推导默认预警线
        // 注：Goods 实体目前没有 AlarmLine 字段，使用默认值
        // 后续可以从 GoodsUnitWeight 或其他配置表获取
        var warningLine = DefaultWarningLine;
        var severeShortageLine = Math.Max(1, warningLine / 2);

        // 创建监控项
        var monitoringItem = new MonitoringItem
        {
            CabinetGroupId = cabinetGroupId,
            SubCode = subCode,
            CurrentTotal = 0,
            LifecycleState = LifecycleState.Normal,
            Severity = Severity.Normal,
            IsInPool = true,
            EnterPoolAt = DateTime.Now,
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };

        // 创建默认策略
        var strategy = new MonitoringStrategy
        {
            CabinetGroupId = cabinetGroupId,
            SubCode = subCode,
            IsWarningEnabled = true,
            IsAutoApplyEnabled = true,
            WarningLine = warningLine,
            SevereShortageLine = severeShortageLine,
            QuantityMode = 0,
            FixedApplyQuantity = 0,
            TargetStockQuantity = 0,
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };

        _context.MonitoringItems.Add(monitoringItem);
        _context.MonitoringStrategies.Add(strategy);
        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "创建监控项: CabinetGroupId={CabinetGroupId}, SubCode={SubCode}, WarningLine={WarningLine}",
            cabinetGroupId, subCode, warningLine);

        return Result.Success(monitoringItem);
    }

    public async Task<Result> DeactivateMonitoringItemAsync(int cabinetGroupId, string subCode)
    {
        var item = await _context.MonitoringItems
            .FirstOrDefaultAsync(m => m.CabinetGroupId == cabinetGroupId && m.SubCode == subCode);

        if (item == null)
            return Result.Failure("监控项不存在");

        if (!item.IsInPool)
            return Result.Success(); // 已经不在池中

        item.IsInPool = false;
        item.ExitPoolAt = DateTime.Now;
        item.UpdatedAt = DateTime.Now;

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "监控项出池: CabinetGroupId={CabinetGroupId}, SubCode={SubCode}",
            cabinetGroupId, subCode);

        return Result.Success();
    }

    public async Task<Result> UpdateCurrentTotalAsync(int cabinetGroupId, string subCode, int currentTotal)
    {
        var item = await _context.MonitoringItems
            .FirstOrDefaultAsync(m => m.CabinetGroupId == cabinetGroupId && m.SubCode == subCode);

        if (item == null)
            return Result.Failure("监控项不存在");

        item.CurrentTotal = currentTotal;
        item.UpdatedAt = DateTime.Now;

        await _context.SaveChangesAsync();

        return Result.Success();
    }

    public async Task<MonitoringItem?> GetMonitoringItemAsync(int cabinetGroupId, string subCode)
    {
        return await _context.MonitoringItems
            .FirstOrDefaultAsync(m => m.CabinetGroupId == cabinetGroupId && m.SubCode == subCode);
    }

    public async Task<IEnumerable<MonitoringItem>> GetActiveMonitoringItemsAsync()
    {
        return await _context.MonitoringItems
            .Where(m => m.IsInPool)
            .OrderBy(m => m.CabinetGroupId)
            .ThenBy(m => m.SubCode)
            .ToListAsync();
    }

    public async Task<IEnumerable<MonitoringItem>> GetMonitoringItemsByCabinetGroupAsync(int cabinetGroupId)
    {
        return await _context.MonitoringItems
            .Where(m => m.CabinetGroupId == cabinetGroupId && m.IsInPool)
            .OrderBy(m => m.SubCode)
            .ToListAsync();
    }

    public async Task<MonitoringStrategy?> GetStrategyAsync(int cabinetGroupId, string subCode)
    {
        return await _context.MonitoringStrategies
            .FirstOrDefaultAsync(s => s.CabinetGroupId == cabinetGroupId && s.SubCode == subCode);
    }

    public async Task<Result> UpdateStrategyAsync(int cabinetGroupId, string subCode, UpdateMonitoringStrategyRequest request)
    {
        var strategy = await _context.MonitoringStrategies
            .FirstOrDefaultAsync(s => s.CabinetGroupId == cabinetGroupId && s.SubCode == subCode);

        if (strategy == null)
            return Result.Failure("监控策略不存在");

        if (request.WarningLine < 0)
            return Result.Failure("预警线不能小于 0");

        if (request.SevereShortageLine < 0)
            return Result.Failure("严重缺货线不能小于 0");

        if (request.SevereShortageLine > request.WarningLine)
            return Result.Failure("严重缺货线不能大于预警线");

        if (request.QuantityMode != 0 && request.QuantityMode != 1)
            return Result.Failure("补货模式无效");

        if (request.FixedApplyQuantity < 0)
            return Result.Failure("固定申领数量不能小于 0");

        if (request.TargetStockQuantity < 0)
            return Result.Failure("目标库存不能小于 0");

        strategy.IsWarningEnabled = request.IsWarningEnabled;
        strategy.IsAutoApplyEnabled = request.IsAutoApplyEnabled;
        strategy.WarningLine = request.WarningLine;
        strategy.SevereShortageLine = request.SevereShortageLine;
        strategy.QuantityMode = request.QuantityMode;
        strategy.FixedApplyQuantity = request.FixedApplyQuantity;
        strategy.TargetStockQuantity = request.TargetStockQuantity;
        // 历史字段兼容：保持旧数据可读
        strategy.DefaultNeedNumber = request.QuantityMode == 0
            ? request.FixedApplyQuantity
            : request.TargetStockQuantity;
        strategy.UpdatedAt = DateTime.Now;

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "更新监控策略: CabinetGroupId={CabinetGroupId}, SubCode={SubCode}, IsWarningEnabled={IsWarningEnabled}, IsAutoApplyEnabled={IsAutoApplyEnabled}, WarningLine={WarningLine}, SevereShortageLine={SevereShortageLine}, QuantityMode={QuantityMode}, FixedApplyQuantity={FixedApplyQuantity}, TargetStockQuantity={TargetStockQuantity}",
            cabinetGroupId,
            subCode,
            request.IsWarningEnabled,
            request.IsAutoApplyEnabled,
            request.WarningLine,
            request.SevereShortageLine,
            request.QuantityMode,
            request.FixedApplyQuantity,
            request.TargetStockQuantity);

        return Result.Success();
    }
}
