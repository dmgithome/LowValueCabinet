using System.Collections.Concurrent;
using System.Threading;
using LowValueCabinet.Application.Common;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Enums;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LowValueCabinet.Infrastructure.Services;

/// <summary>
/// 补货检测服务实现
/// 使用防抖机制，延迟检测补货是否完成
/// </summary>
public class ReplenishDetector : IReplenishDetector, IDisposable
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ReplenishDetector> _logger;
    private readonly JobsOptions _options;

    // 待检测队列：Key = (CabinetGroupId, SubCode)
    private readonly ConcurrentDictionary<(int, string), PendingReplenishCheck> _pendingChecks = new();
    private long _versionSeed;

    // 默认延迟时间（秒）
    private const int DefaultDelaySeconds = 30;

    public ReplenishDetector(
        IServiceProvider serviceProvider,
        ILogger<ReplenishDetector> logger,
        IOptions<JobsOptions> options)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _options = options.Value;
    }

    public void ScheduleReplenishCheck(int cabinetGroupId, string subCode)
    {
        var key = (cabinetGroupId, subCode);
        var delaySeconds = _options.ReplenishDetectDelaySeconds > 0
            ? _options.ReplenishDetectDelaySeconds
            : DefaultDelaySeconds;

        var version = Interlocked.Increment(ref _versionSeed);
        var cts = new CancellationTokenSource();
        var pending = new PendingReplenishCheck(cts, version);

        _pendingChecks.AddOrUpdate(
            key,
            _ =>
            {
                _logger.LogDebug(
                    "补货检测：创建 {CabinetGroupId}/{SubCode} 的检测任务",
                    cabinetGroupId, subCode);
                return pending;
            },
            (_, existing) =>
            {
                existing.CancellationTokenSource.Cancel();
                _logger.LogDebug(
                    "补货检测：刷新 {CabinetGroupId}/{SubCode} 的检测任务",
                    cabinetGroupId, subCode);
                return pending;
            });

        // 启动延迟任务
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), cts.Token);

                // 延迟结束后执行检测
                if (!cts.Token.IsCancellationRequested)
                {
                    await ExecuteCheckAsync(cabinetGroupId, subCode);
                }
            }
            catch (TaskCanceledException)
            {
                // 任务被取消，正常情况
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "补货检测 {CabinetGroupId}/{SubCode} 执行异常",
                    cabinetGroupId, subCode);
            }
            finally
            {
                // 清理
                if (_pendingChecks.TryGetValue(key, out var current) && current.Version == pending.Version)
                {
                    _pendingChecks.TryRemove(key, out _);
                }
                cts.Dispose();
            }
        });

        _logger.LogDebug(
            "补货检测：已调度 {CabinetGroupId}/{SubCode}，延迟 {Delay} 秒",
            cabinetGroupId, subCode, delaySeconds);
    }

    public void CancelReplenishCheck(int cabinetGroupId, string subCode)
    {
        var key = (cabinetGroupId, subCode);
        if (_pendingChecks.TryRemove(key, out var pending))
        {
            pending.CancellationTokenSource.Cancel();
            pending.CancellationTokenSource.Dispose();
            _logger.LogDebug(
                "补货检测：已取消 {CabinetGroupId}/{SubCode}",
                cabinetGroupId, subCode);
        }
    }

    public int GetPendingCount()
    {
        return _pendingChecks.Count;
    }

    public void ClearAll()
    {
        foreach (var kvp in _pendingChecks)
        {
            kvp.Value.CancellationTokenSource.Cancel();
            kvp.Value.CancellationTokenSource.Dispose();
        }
        _pendingChecks.Clear();
        _logger.LogInformation("补货检测：已清除所有待检测项");
    }

    /// <summary>
    /// 执行补货检测
    /// </summary>
    private async Task ExecuteCheckAsync(int cabinetGroupId, string subCode)
    {
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var monitoringPoolService = scope.ServiceProvider.GetRequiredService<IMonitoringPoolService>();
        var stateMachineService = scope.ServiceProvider.GetRequiredService<IMonitoringStateMachineService>();

        // 获取监控项
        var monitoringItem = await context.MonitoringItems
            .FirstOrDefaultAsync(m => m.CabinetGroupId == cabinetGroupId && m.SubCode == subCode);

        if (monitoringItem == null)
        {
            _logger.LogWarning(
                "补货检测：监控项 {CabinetGroupId}/{SubCode} 不存在",
                cabinetGroupId, subCode);
            return;
        }

        // 只处理 WaitingReplenish 或 ApplyFailed 状态
        if (monitoringItem.LifecycleState != LifecycleState.WaitingReplenish
            && monitoringItem.LifecycleState != LifecycleState.ApplyFailed)
        {
            _logger.LogDebug(
                "补货检测：监控项 {CabinetGroupId}/{SubCode} 状态为 {State}，跳过",
                cabinetGroupId, subCode, monitoringItem.LifecycleState);
            return;
        }

        // 获取策略
        var strategy = await monitoringPoolService.GetStrategyAsync(cabinetGroupId, subCode);
        if (strategy == null)
        {
            _logger.LogWarning(
                "补货检测：监控策略 {CabinetGroupId}/{SubCode} 不存在",
                cabinetGroupId, subCode);
            return;
        }

        // 重新计算当前总库存
        var currentTotal = await context.Weights
            .Where(w => w.Cabinet != null
                && w.Cabinet.CabinetGroupId == cabinetGroupId
                && w.SubCode == subCode
                && w.State)
            .SumAsync(w => w.Total);

        _logger.LogDebug(
            "补货检测：{CabinetGroupId}/{SubCode} 当前库存 {CurrentTotal}，预警线 {WarningLine}",
            cabinetGroupId, subCode, currentTotal, strategy.WarningLine);

        // 判断是否已补货（库存超过预警线）
        if (currentTotal > strategy.WarningLine)
        {
            var replenishQuantity = currentTotal - monitoringItem.CurrentTotal;
            if (replenishQuantity < 0) replenishQuantity = 0;

            _logger.LogInformation(
                "补货检测：{CabinetGroupId}/{SubCode} 检测到补货，数量 {Quantity}",
                cabinetGroupId, subCode, replenishQuantity);

            // 通知状态机
            await stateMachineService.OnReplenishDetectedAsync(
                cabinetGroupId, subCode, replenishQuantity);
        }
        else
        {
            _logger.LogDebug(
                "补货检测：{CabinetGroupId}/{SubCode} 库存仍低于预警线，未检测到补货",
                cabinetGroupId, subCode);
        }
    }

    public void Dispose()
    {
        ClearAll();
    }

    private sealed class PendingReplenishCheck
    {
        public PendingReplenishCheck(CancellationTokenSource cancellationTokenSource, long version)
        {
            CancellationTokenSource = cancellationTokenSource;
            Version = version;
        }

        public CancellationTokenSource CancellationTokenSource { get; }
        public long Version { get; }
    }
}
