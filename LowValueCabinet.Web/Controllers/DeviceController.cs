using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LowValueCabinet.Web.Controllers;

/// <summary>
/// 设备控制控制器
/// </summary>
public class DeviceController : Controller
{
    private readonly IDeviceControlService _deviceControlService;
    private readonly ICabinetService _cabinetService;
    private readonly AppDbContext _context;

    public DeviceController(
        IDeviceControlService deviceControlService,
        ICabinetService cabinetService,
        AppDbContext context)
    {
        _deviceControlService = deviceControlService;
        _cabinetService = cabinetService;
        _context = context;
    }

    /// <summary>
    /// 设备列表
    /// </summary>
    public async Task<IActionResult> Index(int? cabinetGroupId)
    {
        var query = _context.Cabinets
            .Include(c => c.CabinetGroup)
            .AsQueryable();

        if (cabinetGroupId.HasValue)
        {
            query = query.Where(c => c.CabinetGroupId == cabinetGroupId.Value);
        }

        var cabinets = await query
            .OrderBy(c => c.CabinetGroupId)
            .ThenBy(c => c.Name)
            .ToListAsync();

        // 获取货架组列表
        ViewBag.CabinetGroups = await _context.CabinetGroups
            .Where(g => g.IsActive)
            .Select(g => new { g.Id, g.Name })
            .ToListAsync();

        ViewBag.SelectedGroupId = cabinetGroupId;

        return View(cabinets);
    }

    /// <summary>
    /// 设置单个货柜背光
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetBackLight(int cabinetId, bool lightOn)
    {
        var cabinet = await _context.Cabinets.FindAsync(cabinetId);
        if (cabinet == null)
        {
            TempData["Error"] = "货柜不存在";
            return RedirectToAction(nameof(Index));
        }

        var result = await _deviceControlService.SetBackLightAsync(cabinet.BroadcastMac ?? cabinet.SdCode ?? "", lightOn);

        if (!result.IsSuccess)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = lightOn ? "背光已开启" : "背光已关闭";
        }

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// 设置所有货柜背光
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAllBackLight(bool lightOn)
    {
        var result = await _deviceControlService.SetAllBackLightAsync(lightOn);

        if (!result.IsSuccess)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = lightOn ? "所有货柜背光已开启" : "所有货柜背光已关闭";
        }

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// 重启单个货柜
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reboot(int cabinetId)
    {
        var cabinet = await _context.Cabinets.FindAsync(cabinetId);
        if (cabinet == null)
        {
            TempData["Error"] = "货柜不存在";
            return RedirectToAction(nameof(Index));
        }

        var result = await _deviceControlService.RebootCabinetAsync(cabinet.BroadcastMac ?? cabinet.SdCode ?? "");

        if (!result.IsSuccess)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = $"货柜 {cabinet.Name} 正在重启";
        }

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// 重启所有货柜
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RebootAll()
    {
        var result = await _deviceControlService.RebootAllCabinetsAsync();

        if (!result.IsSuccess)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = "所有货柜正在重启";
        }

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// 重发货位绑定信息
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendWeightBinding(int cabinetId)
    {
        var result = await _deviceControlService.SendAllWeightBindingsAsync(cabinetId);

        if (!result.IsSuccess)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = "货位绑定信息已重发";
        }

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// 切换整柜显示画面
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCabinetScreen(int cabinetId, int screenPage, bool returnToIndex = false)
    {
        var result = await _deviceControlService.SetCabinetScreenAsync(cabinetId, screenPage);

        if (!result.IsSuccess)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = $"整柜显示画面已切换为{GetScreenPageName(screenPage)}";
        }

        if (returnToIndex)
        {
            return RedirectToAction(nameof(Index));
        }

        return RedirectToAction(nameof(Details), new { id = cabinetId });
    }

    /// <summary>
    /// 货柜详情（货位列表）
    /// </summary>
    public async Task<IActionResult> Details(int id)
    {
        var cabinet = await _context.Cabinets
            .Include(c => c.CabinetGroup)
            .Include(c => c.Weights)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (cabinet == null)
            return NotFound();

        return View(cabinet);
    }

    /// <summary>
    /// 重启单个货位
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RebootWeight(int cabinetId, int weightId)
    {
        var cabinet = await _context.Cabinets.FindAsync(cabinetId);
        var weight = await _context.Weights.FindAsync(weightId);

        if (cabinet == null || weight == null)
        {
            TempData["Error"] = "货柜或货位不存在";
            return RedirectToAction(nameof(Details), new { id = cabinetId });
        }

        var result = await _deviceControlService.RebootWeightAsync(
            cabinet.BroadcastMac ?? cabinet.SdCode ?? "",
            weight.SensorId ?? "");

        if (!result.IsSuccess)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = $"货位 {weight.Name} 正在重启";
        }

        return RedirectToAction(nameof(Details), new { id = cabinetId });
    }

    /// <summary>
    /// 切换单个货位显示画面
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetWeightScreen(int cabinetId, int weightId, int screenPage)
    {
        var result = await _deviceControlService.SetWeightScreenAsync(weightId, screenPage);

        if (!result.IsSuccess)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            TempData["Success"] = $"货位显示画面已切换为{GetScreenPageName(screenPage)}";
        }

        return RedirectToAction(nameof(Details), new { id = cabinetId });
    }

    private static string GetScreenPageName(int screenPage)
    {
        return screenPage == 1 ? "参数显示界面" : "常规显示界面";
    }
}
