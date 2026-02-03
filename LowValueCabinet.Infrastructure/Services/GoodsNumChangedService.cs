using System.Collections.Concurrent;
using System.Threading;
using LowValueCabinet.Application.Common;
using LowValueCabinet.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LowValueCabinet.Infrastructure.Services;

/// <summary>
/// 货位数量变化处理服务实现
/// 使用防抖机制处理传感器上报的库存变化，并驱动监控/补货等后续流程
/// </summary>
public class GoodsNumChangedService : IGoodsNumChangedService
{
    private readonly ILogger<GoodsNumChangedService> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly JobsOptions _jobsOptions;

    // 待处理的传感器变化（带取消令牌）
    private readonly ConcurrentDictionary<string, PendingSensorChange> _pendingChanges = new();
    private long _versionSeed;

    public GoodsNumChangedService(
        ILogger<GoodsNumChangedService> logger,
        IServiceScopeFactory scopeFactory,
        IOptions<JobsOptions> jobsOptions)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
        _jobsOptions = jobsOptions.Value;
    }

    public Task AddSensorValueAsync(SensorValueChange sensorValue)
    {
        if (string.IsNullOrEmpty(sensorValue.SensorId))
        {
            _logger.LogWarning("传感器 ID 为空，忽略此次变化");
            return Task.CompletedTask;
        }

        var sensorId = sensorValue.SensorId;

        var version = Interlocked.Increment(ref _versionSeed);
        var pending = new PendingSensorChange(sensorValue, new CancellationTokenSource(), version);

        _pendingChanges.AddOrUpdate(
            sensorId,
            _key =>
            {
                _ = ProcessChangeAsync(sensorId, pending);
                return pending;
            },
            (_key, existing) =>
            {
                existing.CancellationTokenSource.Cancel();
                _ = ProcessChangeAsync(sensorId, pending);
                return pending;
            });

        return Task.CompletedTask;
    }

    public int GetPendingCount() => _pendingChanges.Count;

    public void ClearAll()
    {
        foreach (var pending in _pendingChanges.Values)
        {
            pending.CancellationTokenSource.Cancel();
        }
        _pendingChanges.Clear();
    }

    private async Task ProcessChangeAsync(string sensorId, PendingSensorChange pending)
    {
        var sensorValue = pending.SensorValue;

        try
        {
            // 等待防抖延迟
            var delayMs = _jobsOptions.GoodsNumChangedDelaySeconds * 1000;
            await Task.Delay(delayMs, pending.CancellationTokenSource.Token);

            // 使用新的作用域处理数据库操作
            using var scope = _scopeFactory.CreateScope();
            var inventoryUpdateUseCase = scope.ServiceProvider.GetRequiredService<IInventoryUpdateUseCase>();
            var result = await inventoryUpdateUseCase.HandleSensorSnapshotAsync(sensorValue);
            if (!result.IsSuccess)
            {
                _logger.LogWarning(
                    "传感器 {SensorId} 库存更新失败: {Error}",
                    sensorId, result.ErrorMessage);
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("传感器 {SensorId} 的处理任务被取消", sensorId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "处理传感器 {SensorId} 数量变化时出错", sensorId);
        }
        finally
        {
            // 仅移除当前这次处理对应的 pending，避免旧任务误删新任务
            if (_pendingChanges.TryGetValue(sensorId, out var current) && current.Version == pending.Version)
            {
                _pendingChanges.TryRemove(sensorId, out _);
            }
            pending.CancellationTokenSource.Dispose();
        }
    }

    /// <summary>
    /// 待处理的传感器变化
    /// </summary>
    private sealed class PendingSensorChange
    {
        public PendingSensorChange(SensorValueChange sensorValue, CancellationTokenSource cancellationTokenSource, long version)
        {
            SensorValue = sensorValue;
            CancellationTokenSource = cancellationTokenSource;
            Version = version;
        }

        public SensorValueChange SensorValue { get; }
        public CancellationTokenSource CancellationTokenSource { get; }
        public long Version { get; }
    }
}
