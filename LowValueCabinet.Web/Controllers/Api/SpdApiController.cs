using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LowValueCabinet.Web.Controllers.Api;

/// <summary>
/// SPD 同步 API 控制器（用于测试和外部调用）
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class SpdApiController : ControllerBase
{
    private readonly ISpdService _spdService;
    private readonly AppDbContext _context;
    private readonly ILogger<SpdApiController> _logger;

    public SpdApiController(
        ISpdService spdService,
        AppDbContext context,
        ILogger<SpdApiController> logger)
    {
        _spdService = spdService;
        _context = context;
        _logger = logger;
    }

    /// <summary>
    /// 同步仓库列表
    /// </summary>
    [HttpPost("sync-repositories")]
    public async Task<IActionResult> SyncRepositories()
    {
        _logger.LogInformation("API: 开始同步仓库");
        var result = await _spdService.SyncRepositoriesAsync();

        if (result.IsSuccess)
        {
            return Ok(new
            {
                success = true,
                message = result.Data?.Message,
                data = result.Data
            });
        }

        return BadRequest(new
        {
            success = false,
            message = result.ErrorMessage
        });
    }

    /// <summary>
    /// 全量同步商品
    /// </summary>
    [HttpPost("sync-all-goods")]
    public async Task<IActionResult> SyncAllGoods()
    {
        _logger.LogInformation("API: 开始全量同步商品");
        var result = await _spdService.SyncAllGoodsAsync();

        if (result.IsSuccess)
        {
            return Ok(new
            {
                success = true,
                message = result.Data?.Message,
                data = result.Data
            });
        }

        return BadRequest(new
        {
            success = false,
            message = result.ErrorMessage
        });
    }

    /// <summary>
    /// 增量同步商品
    /// </summary>
    [HttpPost("sync-goods-incremental")]
    public async Task<IActionResult> SyncGoodsIncremental()
    {
        _logger.LogInformation("API: 开始增量同步商品");
        var result = await _spdService.SyncGoodsIncrementalAsync();

        if (result.IsSuccess)
        {
            return Ok(new
            {
                success = true,
                message = result.Data?.Message,
                data = result.Data
            });
        }

        return BadRequest(new
        {
            success = false,
            message = result.ErrorMessage
        });
    }

    /// <summary>
    /// 获取同步状态
    /// </summary>
    [HttpGet("status")]
    public async Task<IActionResult> GetStatus()
    {
        var goodsCursor = await _spdService.GetCursorAsync("goods");
        var repoCursor = await _spdService.GetCursorAsync("repository");

        var goodsCount = await _context.Goods.CountAsync();
        var repoCount = await _context.RepositoryTrees.CountAsync();

        return Ok(new
        {
            goods = new
            {
                count = goodsCount,
                lastSync = goodsCursor?.LastSyncAt,
                lastResult = goodsCursor?.LastSyncResult,
                lastCount = goodsCursor?.LastSyncCount
            },
            repositories = new
            {
                count = repoCount,
                lastSync = repoCursor?.LastSyncAt,
                lastResult = repoCursor?.LastSyncResult,
                lastCount = repoCursor?.LastSyncCount
            }
        });
    }

    /// <summary>
    /// 获取端点配置
    /// </summary>
    [HttpGet("endpoints")]
    public async Task<IActionResult> GetEndpoints()
    {
        var endpoints = await _context.IntegrationEndpoints
            .Where(e => e.Type == "SPD")
            .Select(e => new
            {
                e.Id,
                e.Name,
                e.Url,
                e.IsEnabled,
                e.Description
            })
            .ToListAsync();

        return Ok(endpoints);
    }
}
