using LowValueCabinet.Application.Common;
using LowValueCabinet.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LowValueCabinet.Infrastructure.Workers;

/// <summary>
/// 连接状态巡检后台任务
/// 定期检测货柜和货位的连接状态
/// </summary>
public class ConnectStateWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ConnectStateWorker> _logger;
    private readonly JobsOptions _options;

    public ConnectStateWorker(
        IServiceProvider serviceProvider,
        ILogger<ConnectStateWorker> logger,
        IOptions<JobsOptions> options)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _options = options.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.ConnectStateCheckEnabled)
        {
            _logger.LogInformation("连接状态巡检已禁用");
            return;
        }

        _logger.LogInformation(
            "连接状态巡检任务启动，间隔: {Interval} 分钟",
            _options.ConnectStateCheckIntervalMinutes);

        // 启动后延迟一段时间再开始巡检，等待系统稳定
        await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await DoCheckAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // 正常取消，不记录错误
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "连接状态巡检异常");
            }

            try
            {
                await Task.Delay(
                    TimeSpan.FromMinutes(_options.ConnectStateCheckIntervalMinutes),
                    stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        _logger.LogInformation("连接状态巡检任务已停止");
    }

    private async Task DoCheckAsync(CancellationToken stoppingToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var connectStateService = scope.ServiceProvider.GetRequiredService<IConnectStateService>();

        _logger.LogInformation("开始连接状态巡检...");

        var result = await connectStateService.RunCheckOnceAsync();

        if (result.IsSuccess && result.Data != null)
        {
            var checkResult = result.Data;

            _logger.LogInformation(
                "连接状态巡检完成: 货柜 {OnlineCabinets}/{TotalCabinets} 在线，货位 {OnlineWeights}/{TotalWeights} 在线",
                checkResult.OnlineCabinets,
                checkResult.TotalCabinets,
                checkResult.OnlineWeights,
                checkResult.TotalWeights);

            // 如果有异常设备，记录警告
            if (checkResult.OfflineCabinets > 0 || checkResult.OfflineWeights > 0)
            {
                _logger.LogWarning(
                    "检测到离线设备: {OfflineCabinets} 个货柜，{OfflineWeights} 个货位",
                    checkResult.OfflineCabinets,
                    checkResult.OfflineWeights);

                // 获取异常设备详情
                await LogAbnormalDevicesAsync(connectStateService);
            }
        }
        else
        {
            _logger.LogWarning("连接状态巡检失败: {Error}", result.ErrorMessage);
        }
    }

    private async Task LogAbnormalDevicesAsync(IConnectStateService connectStateService)
    {
        var abnormalCabinets = await connectStateService.GetAbnormalCabinetsAsync();
        foreach (var cabinet in abnormalCabinets)
        {
            _logger.LogWarning(
                "异常货柜: {CabinetName} ({SdCode}) - {GroupName}",
                cabinet.CabinetName,
                cabinet.SdCode,
                cabinet.CabinetGroupName);
        }

        var abnormalWeights = await connectStateService.GetAbnormalWeightsAsync();
        foreach (var weight in abnormalWeights)
        {
            _logger.LogWarning(
                "异常货位: {WeightName} ({SensorId}) - 所属货柜: {CabinetName}",
                weight.WeightName,
                weight.SensorId,
                weight.CabinetName);
        }
    }
}
