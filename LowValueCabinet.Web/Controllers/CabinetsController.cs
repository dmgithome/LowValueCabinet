using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Entities.Inventory;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace LowValueCabinet.Web.Controllers;

/// <summary>
/// 货柜管理控制器
/// </summary>
public class CabinetsController : Controller
{
    private readonly ICabinetService _cabinetService;
    private readonly IDeviceControlService _deviceControlService;

    public CabinetsController(ICabinetService cabinetService, IDeviceControlService deviceControlService)
    {
        _cabinetService = cabinetService;
        _deviceControlService = deviceControlService;
    }

    public async Task<IActionResult> Index(int? cabinetGroupId, int pageIndex = 1, int pageSize = 20)
    {
        var result = await _cabinetService.GetCabinetsAsync(cabinetGroupId, pageIndex, pageSize);
        var groups = await _cabinetService.GetCabinetGroupsAsync(1, 100);

        ViewBag.CabinetGroups = new SelectList(groups.Items, "Id", "Name", cabinetGroupId);
        ViewBag.SelectedGroupId = cabinetGroupId;

        return View(result);
    }

    public async Task<IActionResult> Create(int? cabinetGroupId)
    {
        var groups = await _cabinetService.GetCabinetGroupsAsync(1, 100);
        ViewBag.CabinetGroups = new SelectList(groups.Items, "Id", "Name", cabinetGroupId);

        // 打开新增页面时默认触发一次设备发现（设备回包后会进入发现列表）
        await _deviceControlService.BroadcastDiscoverCabinetsAsync();

        // 获取已发现的设备列表
        var discoveredDevices = await _deviceControlService.GetDiscoveredDevicesAsync();
        ViewBag.DiscoveredDevices = discoveredDevices;

        return View(new Cabinet { CabinetGroupId = cabinetGroupId ?? 0 });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Cabinet cabinet)
    {
        if (!ModelState.IsValid)
        {
            var groups = await _cabinetService.GetCabinetGroupsAsync(1, 100);
            ViewBag.CabinetGroups = new SelectList(groups.Items, "Id", "Name", cabinet.CabinetGroupId);
            ViewBag.DiscoveredDevices = await _deviceControlService.GetDiscoveredDevicesAsync();
            return View(cabinet);
        }

        var result = await _cabinetService.CreateCabinetAsync(cabinet);
        if (result.IsSuccess)
        {
            TempData["Success"] = "货柜创建成功";
            return RedirectToAction(nameof(Index), new { cabinetGroupId = cabinet.CabinetGroupId });
        }

        ModelState.AddModelError("", result.ErrorMessage ?? "创建失败");
        var groupList = await _cabinetService.GetCabinetGroupsAsync(1, 100);
        ViewBag.CabinetGroups = new SelectList(groupList.Items, "Id", "Name", cabinet.CabinetGroupId);
        ViewBag.DiscoveredDevices = await _deviceControlService.GetDiscoveredDevicesAsync();
        return View(cabinet);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var cabinet = await _cabinetService.GetCabinetByIdAsync(id);
        if (cabinet == null)
            return NotFound();

        var groups = await _cabinetService.GetCabinetGroupsAsync(1, 100);
        ViewBag.CabinetGroups = new SelectList(groups.Items, "Id", "Name", cabinet.CabinetGroupId);

        // 获取已发现的设备列表
        var discoveredDevices = await _deviceControlService.GetDiscoveredDevicesAsync();
        ViewBag.DiscoveredDevices = discoveredDevices;

        return View(cabinet);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Cabinet cabinet)
    {
        if (!ModelState.IsValid)
        {
            var groups = await _cabinetService.GetCabinetGroupsAsync(1, 100);
            ViewBag.CabinetGroups = new SelectList(groups.Items, "Id", "Name", cabinet.CabinetGroupId);
            ViewBag.DiscoveredDevices = await _deviceControlService.GetDiscoveredDevicesAsync();
            return View(cabinet);
        }

        var result = await _cabinetService.UpdateCabinetAsync(cabinet);
        if (result.IsSuccess)
        {
            TempData["Success"] = "货柜更新成功";
            return RedirectToAction(nameof(Index), new { cabinetGroupId = cabinet.CabinetGroupId });
        }

        ModelState.AddModelError("", result.ErrorMessage ?? "更新失败");
        var groupList = await _cabinetService.GetCabinetGroupsAsync(1, 100);
        ViewBag.CabinetGroups = new SelectList(groupList.Items, "Id", "Name", cabinet.CabinetGroupId);
        ViewBag.DiscoveredDevices = await _deviceControlService.GetDiscoveredDevicesAsync();
        return View(cabinet);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, int? cabinetGroupId)
    {
        var result = await _cabinetService.DeleteCabinetAsync(id);
        if (result.IsSuccess)
            TempData["Success"] = "货柜删除成功";
        else
            TempData["Error"] = result.ErrorMessage;

        return RedirectToAction(nameof(Index), new { cabinetGroupId });
    }

    // ========================================
    // 设备发现 API
    // ========================================

    /// <summary>
    /// 广播发现设备
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> DiscoverDevices()
    {
        var result = await _deviceControlService.BroadcastDiscoverCabinetsAsync();
        return Json(new { success = result.IsSuccess, message = result.IsSuccess ? "Mesh 发现命令已发送，请等待设备响应" : result.ErrorMessage });
    }

    /// <summary>
    /// 兼容模式发现设备（TopCommand + Mesh）
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> DiscoverDevicesCompat()
    {
        var result = await _deviceControlService.BroadcastDiscoverCabinetsCompatAsync();
        return Json(new { success = result.IsSuccess, message = result.IsSuccess ? "兼容发现命令已发送（Top + Mesh），请等待设备响应" : result.ErrorMessage });
    }

    /// <summary>
    /// 获取已发现的设备列表
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetDiscoveredDevices()
    {
        var devices = await _deviceControlService.GetDiscoveredDevicesAsync();
        return Json(devices);
    }

    /// <summary>
    /// 清空已发现的设备列表
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> ClearDiscoveredDevices()
    {
        var result = await _deviceControlService.ClearDiscoveredDevicesAsync();
        return Json(new { success = result.IsSuccess });
    }

    /// <summary>
    /// [测试用] 添加模拟发现的设备
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> AddMockDevice(string? mac, string? ip, int deviceType = 1)
    {
        // 生成随机 MAC 地址（如果未提供）
        if (string.IsNullOrEmpty(mac))
        {
            var random = new Random();
            mac = string.Join(":", Enumerable.Range(0, 6).Select(_ => random.Next(256).ToString("X2")));
        }

        // 生成随机 IP 地址（如果未提供）
        if (string.IsNullOrEmpty(ip))
        {
            var random = new Random();
            ip = $"192.168.1.{random.Next(100, 255)}";
        }

        // 直接插入数据库
        using var scope = HttpContext.RequestServices.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<LowValueCabinet.Infrastructure.Data.AppDbContext>();

        var device = new LowValueCabinet.Domain.Entities.Device.SendedMacAndIp
        {
            Mac = mac,
            Ip = ip,
            Name = $"测试设备-{mac[^5..]}",
            DeviceType = deviceType,
            FirmwareVersion = "v1.0.0",
            SentAt = DateTime.Now
        };

        context.SendedMacAndIps.Add(device);
        await context.SaveChangesAsync();

        return Json(new { success = true, message = $"已添加模拟设备: {mac}", device });
    }
}
