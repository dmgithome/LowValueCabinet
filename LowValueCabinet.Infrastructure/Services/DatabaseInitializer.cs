using LowValueCabinet.Application.Common;
using LowValueCabinet.Domain.Entities.Integration;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LowValueCabinet.Infrastructure.Services;

/// <summary>
/// 数据库初始化服务
/// 负责在应用启动时初始化默认配置
/// </summary>
public class DatabaseInitializer
{
    private readonly AppDbContext _context;
    private readonly ILogger<DatabaseInitializer> _logger;
    private readonly SpdOptions _spdOptions;

    public DatabaseInitializer(
        AppDbContext context,
        ILogger<DatabaseInitializer> logger,
        IOptions<SpdOptions> spdOptions)
    {
        _context = context;
        _logger = logger;
        _spdOptions = spdOptions.Value;
    }

    /// <summary>
    /// 初始化默认 SPD 端点配置
    /// </summary>
    public async Task InitializeDefaultEndpointsAsync()
    {
        var existingEndpoints = await _context.IntegrationEndpoints.ToListAsync();

        // 定义默认端点
        var defaultEndpoints = new List<(string Name, string Path, string Description)>
        {
            ("商品字典", _spdOptions.GoodsPath, "SPD 商品字典接口"),
            ("仓库列表", _spdOptions.RepositoryPath, "SPD 仓库列表接口"),
            ("科室申领", _spdOptions.SubmitOrderPath, "SPD 科室申领接口"),
            ("绑定仓库", _spdOptions.BindRepositoryPath, "SPD 绑定仓库接口"),
            ("解绑仓库", _spdOptions.UnbindRepositoryPath, "SPD 解绑仓库接口"),
            ("登录接口", _spdOptions.LoginPath, "SPD 登录接口"),
            ("库存查询", _spdOptions.QueryStockPath, "SPD 库存查询接口"),
        };

        var addedCount = 0;

        foreach (var (name, path, description) in defaultEndpoints)
        {
            // 检查是否已存在
            if (existingEndpoints.Any(e => e.Name == name))
                continue;

            // 构建完整 URL（如果有 BaseUrl）
            var url = string.IsNullOrEmpty(_spdOptions.BaseUrl) || string.IsNullOrEmpty(path)
                ? string.Empty
                : $"{_spdOptions.BaseUrl.TrimEnd('/')}{path}";

            var endpoint = new IntegrationEndpoint
            {
                Name = name,
                Url = url,
                Type = "SPD",
                Description = description,
                IsEnabled = true
            };

            _context.IntegrationEndpoints.Add(endpoint);
            addedCount++;
        }

        if (addedCount > 0)
        {
            await _context.SaveChangesAsync();
            _logger.LogInformation("初始化了 {Count} 个默认 SPD 端点配置", addedCount);
        }
    }

    /// <summary>
    /// 批量更新 SPD 端点的 BaseUrl
    /// </summary>
    public async Task UpdateSpdBaseUrlAsync(string newBaseUrl)
    {
        if (string.IsNullOrEmpty(newBaseUrl))
            return;

        var endpoints = await _context.IntegrationEndpoints
            .Where(e => e.Type == "SPD")
            .ToListAsync();

        // 端点名称到路径的映射
        var pathMap = new Dictionary<string, string>
        {
            { "商品字典", _spdOptions.GoodsPath },
            { "仓库列表", _spdOptions.RepositoryPath },
            { "科室申领", _spdOptions.SubmitOrderPath },
            { "绑定仓库", _spdOptions.BindRepositoryPath },
            { "解绑仓库", _spdOptions.UnbindRepositoryPath },
            { "登录接口", _spdOptions.LoginPath },
            { "库存查询", _spdOptions.QueryStockPath },
        };

        var updatedCount = 0;
        var baseUrl = newBaseUrl.TrimEnd('/');

        foreach (var endpoint in endpoints)
        {
            if (pathMap.TryGetValue(endpoint.Name, out var path) && !string.IsNullOrEmpty(path))
            {
                endpoint.Url = $"{baseUrl}{path}";
                endpoint.UpdatedAt = DateTime.Now;
                updatedCount++;
            }
        }

        if (updatedCount > 0)
        {
            await _context.SaveChangesAsync();
            _logger.LogInformation("批量更新了 {Count} 个 SPD 端点的 BaseUrl 为 {BaseUrl}", updatedCount, baseUrl);
        }
    }
}
