using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Entities.Inventory;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace LowValueCabinet.Web.Controllers;

/// <summary>
/// 货位管理控制器
/// </summary>
public class WeightsController : Controller
{
    private readonly ICabinetService _cabinetService;
    private readonly IDeviceControlService _deviceControlService;
    private readonly AppDbContext _context;

    public WeightsController(
        ICabinetService cabinetService,
        IDeviceControlService deviceControlService,
        AppDbContext context)
    {
        _cabinetService = cabinetService;
        _deviceControlService = deviceControlService;
        _context = context;
    }

    public async Task<IActionResult> Index(int? cabinetId, string? subCode, int pageIndex = 1, int pageSize = 20)
    {
        var result = await _cabinetService.GetWeightsAsync(cabinetId, subCode, pageIndex, pageSize);

        var cabinets = await _cabinetService.GetCabinetsAsync(null, 1, 100);
        ViewBag.Cabinets = new SelectList(cabinets.Items, "Id", "Name", cabinetId);
        ViewBag.SelectedCabinetId = cabinetId;
        ViewBag.SubCode = subCode;

        // 获取当前货柜信息
        if (cabinetId.HasValue)
        {
            var cabinet = await _cabinetService.GetCabinetByIdAsync(cabinetId.Value);
            ViewBag.CurrentCabinet = cabinet;

            // 获取已发现的货位列表
            if (cabinet != null && !string.IsNullOrEmpty(cabinet.SdCode))
            {
                var discoveredWeights = await _deviceControlService.GetDiscoveredWeightsAsync(cabinet.SdCode);
                ViewBag.DiscoveredWeights = discoveredWeights;
            }
        }

        return View(result);
    }

    public async Task<IActionResult> Create(int cabinetId)
    {
        var cabinet = await _cabinetService.GetCabinetByIdAsync(cabinetId);
        if (cabinet == null)
            return NotFound();

        ViewBag.Cabinet = cabinet;

        // 获取已发现的货位列表
        if (!string.IsNullOrEmpty(cabinet.SdCode))
        {
            var discoveredWeights = await _deviceControlService.GetDiscoveredWeightsAsync(cabinet.SdCode);
            ViewBag.DiscoveredWeights = discoveredWeights;
        }

        return View(new Weight { CabinetId = cabinetId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Weight weight)
    {
        if (!ModelState.IsValid)
        {
            var cabinet = await _cabinetService.GetCabinetByIdAsync(weight.CabinetId);
            ViewBag.Cabinet = cabinet;
            if (cabinet != null && !string.IsNullOrEmpty(cabinet.SdCode))
            {
                ViewBag.DiscoveredWeights = await _deviceControlService.GetDiscoveredWeightsAsync(cabinet.SdCode);
            }
            return View(weight);
        }

        var result = await _cabinetService.CreateWeightAsync(weight);
        if (result.IsSuccess)
        {
            TempData["Success"] = "货位创建成功";
            return RedirectToAction(nameof(Index), new { cabinetId = weight.CabinetId });
        }

        ModelState.AddModelError("", result.ErrorMessage ?? "创建失败");
        var cab = await _cabinetService.GetCabinetByIdAsync(weight.CabinetId);
        ViewBag.Cabinet = cab;
        if (cab != null && !string.IsNullOrEmpty(cab.SdCode))
        {
            ViewBag.DiscoveredWeights = await _deviceControlService.GetDiscoveredWeightsAsync(cab.SdCode);
        }
        return View(weight);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var weight = await _cabinetService.GetWeightByIdAsync(id);
        if (weight == null)
            return NotFound();

        // 获取商品列表用于绑定选择
        var goods = await _context.Goods
            .Where(g => g.IsEnabled)
            .OrderBy(g => g.Name)
            .Select(g => new { g.SubCode, Display = $"{g.Name} ({g.SubCode})" })
            .ToListAsync();

        ViewBag.GoodsList = new SelectList(goods, "SubCode", "Display", weight.SubCode);
        ViewBag.CurrentGoods = weight.SubCode != null
            ? await _context.Goods.FirstOrDefaultAsync(g => g.SubCode == weight.SubCode)
            : null;

        // 获取货柜信息
        var cabinet = await _cabinetService.GetCabinetByIdAsync(weight.CabinetId);
        ViewBag.Cabinet = cabinet;

        // 获取已发现的货位列表
        if (cabinet != null && !string.IsNullOrEmpty(cabinet.SdCode))
        {
            var discoveredWeights = await _deviceControlService.GetDiscoveredWeightsAsync(cabinet.SdCode);
            ViewBag.DiscoveredWeights = discoveredWeights;
        }

        return View(weight);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, string? subCode, string? sensorId, string? name)
    {
        var weight = await _cabinetService.GetWeightByIdAsync(id);
        if (weight == null)
            return NotFound();

        // 更新基本信息
        weight.Name = name ?? weight.Name;
        weight.SensorId = sensorId;

        var updateResult = await _cabinetService.UpdateWeightAsync(weight);
        if (!updateResult.IsSuccess)
        {
            TempData["Error"] = updateResult.ErrorMessage;
            return RedirectToAction(nameof(Edit), new { id });
        }

        // 处理绑定变更
        if (weight.SubCode != subCode)
        {
            var bindResult = await _cabinetService.EditWeightBindingAsync(id, subCode);
            if (!bindResult.IsSuccess)
            {
                TempData["Error"] = bindResult.ErrorMessage;
                return RedirectToAction(nameof(Edit), new { id });
            }
        }

        TempData["Success"] = "货位更新成功";
        return RedirectToAction(nameof(Index), new { cabinetId = weight.CabinetId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, int? cabinetId)
    {
        var result = await _cabinetService.DeleteWeightAsync(id);
        if (result.IsSuccess)
            TempData["Success"] = "货位删除成功";
        else
            TempData["Error"] = result.ErrorMessage;

        return RedirectToAction(nameof(Index), new { cabinetId });
    }

    /// <summary>
    /// 快速解绑
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unbind(int id, int? cabinetId)
    {
        var result = await _cabinetService.EditWeightBindingAsync(id, null);
        if (result.IsSuccess)
            TempData["Success"] = "解绑成功";
        else
            TempData["Error"] = result.ErrorMessage;

        return RedirectToAction(nameof(Index), new { cabinetId });
    }

    // ========================================
    // 货位发现 API
    // ========================================

    /// <summary>
    /// 发送获取货位列表命令
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> DiscoverWeights(string cabinetMac)
    {
        if (string.IsNullOrEmpty(cabinetMac))
        {
            return Json(new { success = false, message = "货柜 MAC 地址不能为空" });
        }

        var result = await _deviceControlService.RequestWeightListAsync(cabinetMac);
        return Json(new { success = result.IsSuccess, message = result.IsSuccess ? "获取货位命令已发送，请等待设备响应" : result.ErrorMessage });
    }

    /// <summary>
    /// 获取已发现的货位列表
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetDiscoveredWeights(string cabinetMac)
    {
        if (string.IsNullOrEmpty(cabinetMac))
        {
            return Json(new List<DiscoveredWeight>());
        }

        var weights = await _deviceControlService.GetDiscoveredWeightsAsync(cabinetMac);
        return Json(weights);
    }

    /// <summary>
    /// 清空已发现的货位列表
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> ClearDiscoveredWeights(string? cabinetMac)
    {
        var result = await _deviceControlService.ClearDiscoveredWeightsAsync(cabinetMac);
        return Json(new { success = result.IsSuccess });
    }

    /// <summary>
    /// 批量添加发现的货位
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> BatchAddWeights(int cabinetId, [FromBody] List<string> sensorIds)
    {
        if (sensorIds == null || !sensorIds.Any())
        {
            return Json(new { success = false, message = "请选择要添加的货位" });
        }

        var cabinet = await _cabinetService.GetCabinetByIdAsync(cabinetId);
        if (cabinet == null || string.IsNullOrEmpty(cabinet.SdCode))
        {
            return Json(new { success = false, message = "货柜不存在或未绑定设备" });
        }

        var discoveredWeights = await _deviceControlService.GetDiscoveredWeightsAsync(cabinet.SdCode);
        var successCount = 0;
        var failCount = 0;

        foreach (var sensorId in sensorIds)
        {
            var discovered = discoveredWeights.FirstOrDefault(w => w.SensorId == sensorId);
            if (discovered == null || discovered.IsUsed)
            {
                failCount++;
                continue;
            }

            var weight = new Weight
            {
                CabinetId = cabinetId,
                Name = discovered.Name ?? $"货位-{sensorId[^4..]}",
                SensorId = sensorId,
                SubCode = discovered.SubCode
            };

            var result = await _cabinetService.CreateWeightAsync(weight);
            if (result.IsSuccess)
                successCount++;
            else
                failCount++;
        }

        return Json(new
        {
            success = successCount > 0,
            message = $"成功添加 {successCount} 个货位" + (failCount > 0 ? $"，{failCount} 个失败" : "")
        });
    }

    /// <summary>
    /// [测试用] 添加模拟发现的货位（仅 DEBUG 可用）
    /// </summary>
#if DEBUG
    [HttpPost]
    public async Task<IActionResult> AddMockWeight(string cabinetMac, string? sensorId, string? name)
    {
        if (string.IsNullOrEmpty(cabinetMac))
        {
            return Json(new { success = false, message = "货柜 MAC 地址不能为空" });
        }

        // 生成随机传感器 ID（如果未提供）
        if (string.IsNullOrEmpty(sensorId))
        {
            var random = new Random();
            sensorId = $"SENSOR-{random.Next(1000, 9999):D4}";
        }

        // 直接插入数据库
        var sensor = new LowValueCabinet.Domain.Entities.Device.NeighborSensor
        {
            CabinetMac = cabinetMac,
            SensorId = sensorId,
            Name = name ?? $"货位-{sensorId[^4..]}",
            SubCode = null,
            FirmwareVersion = "v1.0.0",
            DiscoveredAt = DateTime.Now
        };

        _context.NeighborSensors.Add(sensor);
        await _context.SaveChangesAsync();

        return Json(new { success = true, message = $"已添加模拟货位: {sensorId}", sensor });
    }
#else
    [HttpPost]
    public IActionResult AddMockWeight(string cabinetMac, string? sensorId, string? name)
    {
        return NotFound();
    }
#endif
}
