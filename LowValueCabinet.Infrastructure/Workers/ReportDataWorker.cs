using LowValueCabinet.Application.Common;
using LowValueCabinet.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LowValueCabinet.Infrastructure.Workers;

/// <summary>
/// 中心库数据上报后台任务
/// </summary>
public class ReportDataWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ReportDataWorker> _logger;
    private readonly CentralDbOptions _options;

    public ReportDataWorker(
        IServiceProvider serviceProvider,
        ILogger<ReportDataWorker> logger,
        IOptions<CentralDbOptions> options)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _options = options.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("中心库上报已禁用");
            return;
        }

        if (string.IsNullOrEmpty(_options.ReportUrl))
        {
            _logger.LogWarning("中心库上报接口未配置，任务不启动");
            return;
        }

        _logger.LogInformation(
            "中心库上报任务启动，间隔: {Interval} 分钟",
            _options.ReportIntervalMinutes);

        // 启动后延迟一段时间再开始上报
        await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await DoReportAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "中心库上报异常");
            }

            try
            {
                await Task.Delay(
                    TimeSpan.FromMinutes(_options.ReportIntervalMinutes),
                    stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        _logger.LogInformation("中心库上报任务已停止");
    }

    private async Task DoReportAsync(CancellationToken stoppingToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var reportService = scope.ServiceProvider.GetRequiredService<IReportDataService>();

        var result = await reportService.ReportDataOnceAsync();

        if (!result.IsSuccess)
        {
            _logger.LogWarning("中心库上报失败: {Error}", result.ErrorMessage);
        }
    }
}
