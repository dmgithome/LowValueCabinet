using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Enums;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LowValueCabinet.Web.Controllers;

/// <summary>
/// 申领管理控制器
/// </summary>
public class ApplyController : Controller
{
    private readonly IApplyService _applyService;
    private readonly AppDbContext _context;

    public ApplyController(IApplyService applyService, AppDbContext context)
    {
        _applyService = applyService;
        _context = context;
    }

    /// <summary>
    /// 申领单列表
    /// </summary>
    public async Task<IActionResult> Index(
        int? cabinetGroupId,
        ApplyOrderState? state,
        DateTime? startDate,
        DateTime? endDate,
        int page = 1)
    {
        var filter = new ApplyOrderFilter
        {
            CabinetGroupId = cabinetGroupId,
            State = state,
            StartDate = startDate,
            EndDate = endDate
        };

        var result = await _applyService.GetApplyOrdersAsync(filter, page, 20);

        // 获取货架组列表用于筛选
        ViewBag.CabinetGroups = await _context.CabinetGroups
            .Where(g => g.IsActive)
            .Select(g => new { g.Id, g.Name })
            .ToListAsync();

        ViewBag.CurrentFilter = filter;
        ViewBag.CurrentPage = page;

        return View(result);
    }

    /// <summary>
    /// 申领单详情
    /// </summary>
    public async Task<IActionResult> Details(Guid id)
    {
        var order = await _applyService.GetApplyOrderWithItemsAsync(id);
        if (order == null)
            return NotFound();

        // 获取货架组名称
        var cabinetGroup = await _context.CabinetGroups
            .FirstOrDefaultAsync(g => g.Id == order.CabinetGroupId);
        ViewBag.CabinetGroupName = cabinetGroup?.Name ?? "未知";

        return View(order);
    }

    /// <summary>
    /// 重试提交
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Retry(Guid id)
    {
        var result = await _applyService.RetrySubmitAsync(id);

        if (!result.IsSuccess)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = "重试提交成功";
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>
    /// 标记为已完成
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkCompleted(Guid id)
    {
        var result = await _applyService.MarkAsCompletedAsync(id);

        if (!result.IsSuccess)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = "已标记为完成";
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>
    /// 取消申领单
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(Guid id)
    {
        var result = await _applyService.CancelApplyOrderAsync(id);

        if (!result.IsSuccess)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = "申领单已取消";
        }

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// 标记明细为已补货
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkItemReplenished(Guid orderId, Guid itemId)
    {
        var result = await _applyService.MarkItemAsReplenishedAsync(itemId);

        if (!result.IsSuccess)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = "已标记为已补货";
        }

        return RedirectToAction(nameof(Details), new { id = orderId });
    }
}
