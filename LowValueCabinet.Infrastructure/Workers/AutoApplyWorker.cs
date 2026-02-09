using LowValueCabinet.Application.Common;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Entities.Settings;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LowValueCabinet.Infrastructure.Workers;

/// <summary>
/// 自动申领后台任务
/// 根据配置定时检查并执行自动申领
/// </summary>
public class AutoApplyWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AutoApplyWorker> _logger;
    private readonly JobsOptions _options;

    // 检查间隔（分钟）
    private const int CheckIntervalMinutes = 1;

    public AutoApplyWorker(
        IServiceProvider serviceProvider,
        ILogger<AutoApplyWorker> logger,
        IOptions<JobsOptions> options)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _options = options.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("自动申领任务启动");

        // 启动后延迟一段时间再开始
        await Task.Delay(TimeSpan.FromSeconds(60), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CheckAndExecuteAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "自动申领任务执行异常");
            }

            // 每分钟检查一次是否需要执行
            await Task.Delay(TimeSpan.FromMinutes(CheckIntervalMinutes), stoppingToken);
        }
    }

    /// <summary>
    /// 检查并执行自动申领
    /// </summary>
    private async Task CheckAndExecuteAsync(CancellationToken stoppingToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // 获取自动申领设置
        var settings = await context.SetAutoApplications.FirstOrDefaultAsync(stoppingToken);
        if (settings == null || !settings.Enabled)
        {
            return;
        }

        // 检查是否应该执行
        if (!ShouldExecute(settings))
        {
            return;
        }

        _logger.LogInformation("开始执行自动申领（触发模式={TriggerMode}）...", settings.TriggerMode);

        // 执行自动申领，传递触发模式
        var applyService = scope.ServiceProvider.GetRequiredService<IApplyService>();
        var result = await applyService.AutoApplyForShortageAsync(settings.TriggerMode);

        // 更新最后执行时间
        settings.LastExecuteTime = DateTime.Now;
        settings.UpdatedAt = DateTime.Now;
        await context.SaveChangesAsync(stoppingToken);

        if (result.IsSuccess)
        {
            var data = result.Data;
            _logger.LogInformation(
                "自动申领执行完成：成功 {SuccessCount}，失败 {FailedCount}，跳过 {SkippedCount}",
                data?.SuccessCount ?? 0, data?.FailedCount ?? 0, data?.SkippedCount ?? 0);
        }
        else
        {
            _logger.LogWarning("自动申领执行失败: {Error}", result.ErrorMessage);
        }
    }

    /// <summary>
    /// 判断是否应该执行自动申领
    /// </summary>
    private bool ShouldExecute(SetAutoApplication settings)
    {
        var now = DateTime.Now;

        switch (settings.TimeMode)
        {
            case 0: // 按间隔
                return ShouldExecuteByInterval(settings, now);

            case 1: // 按时间点
                return ShouldExecuteByTimePoints(settings, now);

            case 2: // 按周
                return ShouldExecuteByWeekDays(settings, now);

            default:
                return false;
        }
    }

    /// <summary>
    /// 按间隔判断是否执行
    /// </summary>
    private bool ShouldExecuteByInterval(SetAutoApplication settings, DateTime now)
    {
        if (settings.IntervalMinutes <= 0)
            return false;

        if (!settings.LastExecuteTime.HasValue)
            return true;

        var nextExecuteTime = settings.LastExecuteTime.Value.AddMinutes(settings.IntervalMinutes);
        return now >= nextExecuteTime;
    }

    /// <summary>
    /// 按时间点判断是否执行
    /// </summary>
    private bool ShouldExecuteByTimePoints(SetAutoApplication settings, DateTime now)
    {
        if (string.IsNullOrEmpty(settings.ExecuteTimePoints))
            return false;

        var timePoints = settings.ExecuteTimePoints.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var currentTime = now.ToString("HH:mm");

        foreach (var timePoint in timePoints)
        {
            var trimmedTime = timePoint.Trim();
            if (trimmedTime == currentTime)
            {
                // 检查今天是否已经在这个时间点执行过
                if (settings.LastExecuteTime.HasValue)
                {
                    var lastDate = settings.LastExecuteTime.Value.Date;
                    var lastTime = settings.LastExecuteTime.Value.ToString("HH:mm");
                    if (lastDate == now.Date && lastTime == trimmedTime)
                    {
                        return false; // 今天这个时间点已经执行过
                    }
                }
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 按周判断是否执行
    /// </summary>
    private bool ShouldExecuteByWeekDays(SetAutoApplication settings, DateTime now)
    {
        if (string.IsNullOrEmpty(settings.ExecuteWeekDays))
            return false;

        // 获取当前是周几（1=周一，7=周日）
        var currentDayOfWeek = (int)now.DayOfWeek;
        if (currentDayOfWeek == 0) currentDayOfWeek = 7; // 周日转为 7

        var weekDays = settings.ExecuteWeekDays.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var isValidDay = weekDays.Any(d => int.TryParse(d.Trim(), out var day) && day == currentDayOfWeek);

        if (!isValidDay)
            return false;

        // 检查今天是否已经执行过
        if (settings.LastExecuteTime.HasValue && settings.LastExecuteTime.Value.Date == now.Date)
        {
            return false;
        }

        // 如果配置了时间点，则按时间点执行
        if (!string.IsNullOrEmpty(settings.ExecuteTimePoints))
        {
            return ShouldExecuteByTimePoints(settings, now);
        }

        // 否则在当天第一次检查时执行
        return true;
    }
}
