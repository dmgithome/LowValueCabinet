using LowValueCabinet.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace LowValueCabinet.Web.Controllers;

/// <summary>
/// 连接状态控制器
/// </summary>
public class ConnectStateController : Controller
{
    private readonly IConnectStateService _connectStateService;

    public ConnectStateController(IConnectStateService connectStateService)
    {
        _connectStateService = connectStateService;
    }

    /// <summary>
    /// 连接状态概览
    /// </summary>
    public async Task<IActionResult> Index()
    {
        var cabinetStates = await _connectStateService.GetCabinetStatesAsync();
        var weightStates = await _connectStateService.GetWeightStatesAsync();

        var viewModel = new ConnectStateViewModel
        {
            CabinetStates = cabinetStates.ToList(),
            WeightStates = weightStates.ToList()
        };

        return View(viewModel);
    }

    /// <summary>
    /// 获取异常货柜列表（API）
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> AbnormalCabinets()
    {
        var abnormalCabinets = await _connectStateService.GetAbnormalCabinetsAsync();
        return Json(abnormalCabinets);
    }

    /// <summary>
    /// 获取异常货位列表（API）
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> AbnormalWeights()
    {
        var abnormalWeights = await _connectStateService.GetAbnormalWeightsAsync();
        return Json(abnormalWeights);
    }

    /// <summary>
    /// 手动执行一次连接状态检测
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RunCheck()
    {
        var result = await _connectStateService.RunCheckOnceAsync();

        if (!result.IsSuccess)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else
        {
            var checkResult = result.Data!;
            TempData["Success"] = $"检测完成：货柜 {checkResult.OnlineCabinets}/{checkResult.TotalCabinets} 在线，" +
                                  $"货位 {checkResult.OnlineWeights}/{checkResult.TotalWeights} 在线";
        }

        return RedirectToAction(nameof(Index));
    }
}

/// <summary>
/// 连接状态视图模型
/// </summary>
public class ConnectStateViewModel
{
    public List<CabinetConnectState> CabinetStates { get; set; } = new();
    public List<WeightConnectState> WeightStates { get; set; } = new();

    public int TotalCabinets => CabinetStates.Count;
    public int OnlineCabinets => CabinetStates.Count(c => c.State == "正常");
    public int OfflineCabinets => CabinetStates.Count(c => c.State == "异常");

    public int TotalWeights => WeightStates.Count;
    public int OnlineWeights => WeightStates.Count(w => w.State == "正常");
    public int OfflineWeights => WeightStates.Count(w => w.State == "异常");
}
