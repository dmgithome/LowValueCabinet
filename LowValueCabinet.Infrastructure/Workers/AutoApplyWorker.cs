using LowValueCabinet.Application.Common;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Entities.Settings;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Globalization;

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
        if (settings == null || !settings.Enabled || !settings.GlobalWarningEnabled)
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

            if (data?.Errors.Count > 0)
            {
                foreach (var error in data.Errors.Where(error => !string.IsNullOrWhiteSpace(error)))
                {
                    _logger.LogWarning("自动申领执行明细: {Error}", error);
                }
            }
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

        if (!TryParseWeekDays(settings.ExecuteWeekDays, out var weekDays))
        {
            return false;
        }

        if (!TryParseTimePoints(settings.ExecuteTimePoints, out var timePoints))
        {
            return false;
        }

        var currentDayOfWeek = (int)now.DayOfWeek;
        if (currentDayOfWeek == 0)
        {
            currentDayOfWeek = 7;
        }

        if (!weekDays.Contains(currentDayOfWeek))
        {
            return false;
        }

        var currentTime = now.ToString("HH:mm");
        if (!timePoints.Contains(currentTime, StringComparer.Ordinal))
        {
            return false;
        }

        // 防止同一天同一时刻重复执行
        if (settings.LastExecuteTime.HasValue
            && settings.LastExecuteTime.Value.Date == now.Date
            && settings.LastExecuteTime.Value.ToString("HH:mm") == currentTime)
        {
            return false;
        }

        return true;
    }

    private static bool TryParseWeekDays(string? rawValue, out HashSet<int> weekDays)
    {
        weekDays = new HashSet<int>();
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return false;
        }

        foreach (var segment in rawValue.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!int.TryParse(segment, out var day) || day < 1 || day > 7)
            {
                return false;
            }

            weekDays.Add(day);
        }

        return weekDays.Count > 0;
    }

    private static bool TryParseTimePoints(string? rawValue, out List<string> timePoints)
    {
        timePoints = new List<string>();
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return false;
        }

        foreach (var segment in rawValue.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!TimeSpan.TryParseExact(segment, @"hh\:mm", CultureInfo.InvariantCulture, out var time))
            {
                return false;
            }

            var value = time.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            if (!timePoints.Contains(value, StringComparer.Ordinal))
            {
                timePoints.Add(value);
            }
        }

        return timePoints.Count > 0;
    }
}
