using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Entities.Inventory;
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
    private readonly ICabinetService _cabinetService;
    private readonly AppDbContext _context;
    private readonly ILogger<SpdApiController> _logger;

    public SpdApiController(
        ISpdService spdService,
        ICabinetService cabinetService,
        AppDbContext context,
        ILogger<SpdApiController> logger)
    {
        _spdService = spdService;
        _cabinetService = cabinetService;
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

    /// <summary>
    /// 创建货架组并绑定 SPD 仓库
    /// </summary>
    [HttpPost("cabinet-groups")]
    public async Task<IActionResult> CreateCabinetGroup([FromBody] SaveCabinetGroupRequest request)
    {
        var validationMessage = ValidateSaveRequest(request);
        if (validationMessage != null)
        {
            return BadRequest(new { success = false, message = validationMessage });
        }

        var group = new CabinetGroup
        {
            Name = request.Name.Trim(),
            Code = NormalizeOptionalText(request.Code),
            RpId = request.RpId,
            Location = NormalizeOptionalText(request.Location),
            DepName = NormalizeOptionalText(request.DepName),
            DepLocation = NormalizeOptionalText(request.DepLocation),
            IsActive = request.IsActive
        };

        if (request.RpId > 0)
        {
            var repo = await _context.RepositoryTrees.FirstOrDefaultAsync(r => r.RpId == request.RpId);
            if (repo == null)
            {
                return BadRequest(new { success = false, message = "选择的 SPD 仓库不存在，请先同步仓库数据" });
            }

            group.BindRepName = repo.Name;
        }

        var result = await _cabinetService.CreateCabinetGroupAsync(group);
        if (!result.IsSuccess)
        {
            return BadRequest(new { success = false, message = result.ErrorMessage });
        }

        return Ok(new
        {
            success = true,
            message = "货架组创建成功",
            data = new
            {
                id = result.Data?.Id,
                redirectUrl = "/CabinetGroups"
            }
        });
    }

    /// <summary>
    /// 更新货架组的 SPD 仓库绑定
    /// </summary>
    [HttpPut("cabinet-groups/{id:int}")]
    public async Task<IActionResult> UpdateCabinetGroup(int id, [FromBody] SaveCabinetGroupRequest request)
    {
        if (id <= 0)
        {
            return BadRequest(new { success = false, message = "货架组 ID 无效" });
        }

        var validationMessage = ValidateSaveRequest(request);
        if (validationMessage != null)
        {
            return BadRequest(new { success = false, message = validationMessage });
        }

        string? bindRepName = null;
        if (request.RpId > 0)
        {
            var repo = await _context.RepositoryTrees.FirstOrDefaultAsync(r => r.RpId == request.RpId);
            if (repo == null)
            {
                return BadRequest(new { success = false, message = "选择的 SPD 仓库不存在，请先同步仓库数据" });
            }

            bindRepName = repo.Name;
        }

        var group = new CabinetGroup
        {
            Id = id,
            Name = request.Name.Trim(),
            Code = NormalizeOptionalText(request.Code),
            RpId = request.RpId,
            BindRepName = bindRepName,
            Location = NormalizeOptionalText(request.Location),
            DepName = NormalizeOptionalText(request.DepName),
            DepLocation = NormalizeOptionalText(request.DepLocation),
            IsActive = request.IsActive
        };

        var result = await _cabinetService.UpdateCabinetGroupAsync(group);
        if (!result.IsSuccess)
        {
            return BadRequest(new { success = false, message = result.ErrorMessage });
        }

        return Ok(new
        {
            success = true,
            message = "货架组更新成功",
            data = new { redirectUrl = "/CabinetGroups" }
        });
    }

    private static string? ValidateSaveRequest(SaveCabinetGroupRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return "货架组名称不能为空";
        }

        return null;
    }

    private static string? NormalizeOptionalText(string? input)
    {
        return string.IsNullOrWhiteSpace(input) ? null : input.Trim();
    }

    public sealed class SaveCabinetGroupRequest
    {
        public string Name { get; set; } = string.Empty;
        public string? Code { get; set; }
        public int RpId { get; set; }
        public string? Location { get; set; }
        public string? DepName { get; set; }
        public string? DepLocation { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
