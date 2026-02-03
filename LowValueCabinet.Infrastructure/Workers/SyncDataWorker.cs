using LowValueCabinet.Application.Common;
using LowValueCabinet.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LowValueCabinet.Infrastructure.Workers;

/// <summary>
/// SPD 数据同步后台任务
/// </summary>
public class SyncDataWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<SyncDataWorker> _logger;
    private readonly SpdOptions _options;

    public SyncDataWorker(
        IServiceProvider serviceProvider,
        ILogger<SyncDataWorker> logger,
        IOptions<SpdOptions> options)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _options = options.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("SPD 同步已禁用");
            return;
        }

        _logger.LogInformation("SPD 数据同步任务启动，间隔: {Interval} 分钟", _options.SyncIntervalMinutes);

        // 启动后延迟一段时间再开始同步
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await DoSyncAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SPD 数据同步异常");
            }

            await Task.Delay(TimeSpan.FromMinutes(_options.SyncIntervalMinutes), stoppingToken);
        }
    }

    private async Task DoSyncAsync(CancellationToken stoppingToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var spdService = scope.ServiceProvider.GetRequiredService<ISpdService>();

        _logger.LogInformation("开始 SPD 数据同步...");

        // 同步仓库
        if (!stoppingToken.IsCancellationRequested)
        {
            var repoResult = await spdService.SyncRepositoriesAsync();
            if (repoResult.IsSuccess)
            {
                _logger.LogInformation("仓库同步完成: {Message}", repoResult.Data?.Message);
            }
            else
            {
                _logger.LogWarning("仓库同步失败: {Error}", repoResult.ErrorMessage);
            }
        }

        // 同步商品（增量）
        if (!stoppingToken.IsCancellationRequested)
        {
            var goodsResult = await spdService.SyncGoodsIncrementalAsync();
            if (goodsResult.IsSuccess)
            {
                _logger.LogInformation("商品同步完成: {Message}", goodsResult.Data?.Message);
            }
            else
            {
                _logger.LogWarning("商品同步失败: {Error}", goodsResult.ErrorMessage);
            }
        }

        _logger.LogInformation("SPD 数据同步完成");
    }
}
