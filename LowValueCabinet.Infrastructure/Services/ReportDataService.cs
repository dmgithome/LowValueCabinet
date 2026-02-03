using System.Text.Json;
using LowValueCabinet.Application.Common;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LowValueCabinet.Infrastructure.Services;

/// <summary>
/// 中心库数据上报服务实现
/// </summary>
public class ReportDataService : IReportDataService
{
    private readonly AppDbContext _context;
    private readonly ILogger<ReportDataService> _logger;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly CentralDbOptions _options;

    public ReportDataService(
        AppDbContext context,
        ILogger<ReportDataService> logger,
        IHttpClientFactory httpClientFactory,
        IOptions<CentralDbOptions> options)
    {
        _context = context;
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
    }

    public async Task<Result> ReportDataOnceAsync()
    {
        if (!_options.Enabled)
        {
            _logger.LogDebug("中心库上报已禁用");
            return Result.Success();
        }

        if (string.IsNullOrEmpty(_options.ReportUrl))
        {
            _logger.LogWarning("中心库上报接口为空，跳过上报");
            return Result.Failure("上报接口未配置");
        }

        try
        {
            _logger.LogInformation("开始向中心库上报数据...");

            var reportData = await GetReportDataAsync();
            var dataList = reportData.ToList();

            if (!dataList.Any())
            {
                _logger.LogInformation("无上报数据");
                return Result.Success();
            }

            // 发送数据
            var client = _httpClientFactory.CreateClient("Spd");
            var json = JsonSerializer.Serialize(dataList);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            var response = await client.PostAsync(_options.ReportUrl, content);
            var responseBody = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation(
                    "中心库上报成功: 共 {Count} 条数据",
                    dataList.Count);
                return Result.Success();
            }
            else
            {
                _logger.LogWarning(
                    "中心库上报失败: {StatusCode} - {Response}",
                    response.StatusCode, responseBody);
                return Result.Failure($"上报失败: {response.StatusCode}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "中心库上报异常");
            return Result.Failure($"上报异常: {ex.Message}");
        }
    }

    public async Task<IEnumerable<CabinetReportData>> GetReportDataAsync()
    {
        var result = new List<CabinetReportData>();

        // 获取绑定了仓库的货架组
        var cabinetGroups = await _context.CabinetGroups
            .Where(g => g.RpId != 0)
            .Include(g => g.Cabinets)
                .ThenInclude(c => c.Weights)
            .ToListAsync();

        if (!cabinetGroups.Any())
        {
            _logger.LogDebug("不存在绑定仓库的货架组");
            return result;
        }

        foreach (var group in cabinetGroups)
        {
            var depLocation = group.DepLocation ?? group.Location;

            foreach (var cabinet in group.Cabinets)
            {
                var reportData = new CabinetReportData
                {
                    DepName = group.Name,
                    DepMac = group.Code,
                    DepLocation = depLocation,
                    DeviceName = cabinet.Name,
                    DeviceType = 2,
                    DeviceIP = cabinet.SdIp,
                    DeviceState = cabinet.Desc != "异常" ? 1 : 0,
                    SpecificationsCount = cabinet.Weights
                        .Where(w => !string.IsNullOrEmpty(w.SubCode))
                        .Select(w => w.SubCode)
                        .Distinct()
                        .Count(),
                    GoodsCount = cabinet.Weights.Sum(w => w.Total)
                };

                result.Add(reportData);
            }
        }

        return result;
    }
}
