using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LowValueCabinet.Web.Controllers.Api;

/// <summary>
/// 申领相关 API（用于前端 fetch/XHR 调试）
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class ApplyApiController : ControllerBase
{
    private readonly IApplyService _applyService;
    private readonly IMonitoringPoolService _monitoringPoolService;
    private readonly IMonitoringStateMachineService _stateMachineService;
    private readonly AppDbContext _context;
    private readonly ILogger<ApplyApiController> _logger;

    public ApplyApiController(
        IApplyService applyService,
        IMonitoringPoolService monitoringPoolService,
        IMonitoringStateMachineService stateMachineService,
        AppDbContext context,
        ILogger<ApplyApiController> logger)
    {
        _applyService = applyService;
        _monitoringPoolService = monitoringPoolService;
        _stateMachineService = stateMachineService;
        _context = context;
        _logger = logger;
    }

    [HttpPost("retry/{id:guid}")]
    public async Task<IActionResult> Retry(Guid id)
    {
        var result = await _applyService.RetrySubmitAsync(id);
        if (!result.IsSuccess)
        {
            return BadRequest(new { success = false, message = result.ErrorMessage });
        }

        return Ok(new { success = true, message = "重试提交成功" });
    }

    [HttpPost("mark-completed/{id:guid}")]
    public async Task<IActionResult> MarkCompleted(Guid id)
    {
        var result = await _applyService.MarkAsCompletedAsync(id);
        if (!result.IsSuccess)
        {
            return BadRequest(new { success = false, message = result.ErrorMessage });
        }

        return Ok(new { success = true, message = "已标记为完成" });
    }

    [HttpPost("cancel/{id:guid}")]
    public async Task<IActionResult> Cancel(Guid id)
    {
        var result = await _applyService.CancelApplyOrderAsync(id);
        if (!result.IsSuccess)
        {
            return BadRequest(new { success = false, message = result.ErrorMessage });
        }

        return Ok(new { success = true, message = "申领单已取消", data = new { redirectUrl = "/Apply" } });
    }

    [HttpPost("mark-item-replenished")]
    public async Task<IActionResult> MarkItemReplenished([FromBody] MarkItemReplenishedRequest request)
    {
        if (request.ItemId == Guid.Empty)
        {
            return BadRequest(new { success = false, message = "明细项 ID 不能为空" });
        }

        var result = await _applyService.MarkItemAsReplenishedAsync(request.ItemId);
        if (!result.IsSuccess)
        {
            return BadRequest(new { success = false, message = result.ErrorMessage });
        }

        return Ok(new { success = true, message = "已标记为已补货" });
    }

    [HttpPost("manual-apply")]
    public async Task<IActionResult> ManualApply([FromBody] ManualApplyRequest request)
    {
        if (request.CabinetGroupId <= 0 || string.IsNullOrWhiteSpace(request.SubCode))
        {
            return BadRequest(new { success = false, message = "参数不完整" });
        }

        var strategy = await _monitoringPoolService.GetStrategyAsync(request.CabinetGroupId, request.SubCode);
        if (strategy == null)
        {
            return BadRequest(new { success = false, message = "监控策略不存在" });
        }

        var monitoringItem = await _monitoringPoolService.GetMonitoringItemAsync(request.CabinetGroupId, request.SubCode);
        var currentTotal = monitoringItem?.CurrentTotal ?? 0;
        var goods = await _context.Goods
            .AsNoTracking()
            .FirstOrDefaultAsync(g => g.SubCode == request.SubCode);
        var calculation = ApplyQuantityCalculator.Calculate(strategy, currentTotal, goods?.SellPkgUnitNum);

        if (!calculation.IsConfigured)
        {
            return BadRequest(new { success = false, message = BuildApplyQuantityNotConfiguredMessage(request.SubCode) });
        }

        if (calculation.RoundedQuantity <= 0)
        {
            return BadRequest(new { success = false, message = $"商品 {request.SubCode} 当前库存已满足目标，当前无需申领。" });
        }

        var quantity = calculation.RoundedQuantity;

        _logger.LogInformation(
            "API: 手动申领 CabinetGroupId={CabinetGroupId}, SubCode={SubCode}, Quantity={Quantity}",
            request.CabinetGroupId,
            request.SubCode,
            quantity);

        var result = await _applyService.ManualApplyAsync(request.CabinetGroupId, request.SubCode, quantity, User.Identity?.Name);
        if (!result.IsSuccess)
        {
            return BadRequest(new { success = false, message = result.ErrorMessage });
        }

        return Ok(new { success = true, message = $"申领单 {result.Data?.Code} 已创建" });
    }

    [HttpPost("retry-apply")]
    public async Task<IActionResult> RetryApply([FromBody] RetryApplyRequest request)
    {
        if (request.CabinetGroupId <= 0 || string.IsNullOrWhiteSpace(request.SubCode))
        {
            return BadRequest(new { success = false, message = "参数不完整" });
        }

        var result = await _stateMachineService.OnRetryApplyAsync(request.CabinetGroupId, request.SubCode);
        if (!result.IsSuccess)
        {
            return BadRequest(new { success = false, message = result.ErrorMessage });
        }

        return Ok(new { success = true, message = "已重置为待申领状态" });
    }

    public sealed class MarkItemReplenishedRequest
    {
        public Guid OrderId { get; set; }
        public Guid ItemId { get; set; }
    }

    public sealed class ManualApplyRequest
    {
        public int CabinetGroupId { get; set; }
        public string SubCode { get; set; } = string.Empty;
    }

    public sealed class RetryApplyRequest
    {
        public int CabinetGroupId { get; set; }
        public string SubCode { get; set; } = string.Empty;
    }

    private static string BuildApplyQuantityNotConfiguredMessage(string subCode)
    {
        return $"商品 {subCode} 的申领数量未配置，请先在监控中心-策略配置中维护申领数量";
    }
}
