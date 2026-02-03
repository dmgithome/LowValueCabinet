using LowValueCabinet.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace LowValueCabinet.Web.Controllers.Api;

/// <summary>
/// 库存 API 控制器
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class InventoryController : ControllerBase
{
    private readonly IInventoryService _inventoryService;
    private readonly IGoodsNumChangedService _goodsNumChangedService;
    private readonly ILogger<InventoryController> _logger;

    public InventoryController(
        IInventoryService inventoryService,
        IGoodsNumChangedService goodsNumChangedService,
        ILogger<InventoryController> logger)
    {
        _inventoryService = inventoryService;
        _goodsNumChangedService = goodsNumChangedService;
        _logger = logger;
    }

    /// <summary>
    /// 更新货位库存（来自称重设备推送）
    /// 使用防抖机制处理，并驱动监控/补货等后续流程
    /// </summary>
    [HttpPost("update")]
    public async Task<IActionResult> UpdateWeightSnapshot([FromBody] UpdateWeightRequest request)
    {
        if (string.IsNullOrEmpty(request.SensorId))
            return BadRequest(new { success = false, message = "传感器 ID 不能为空" });

        // 使用 GoodsNumChangedService 统一处理：防抖 + 写库 + 监控状态机 + 补货检测
        await _goodsNumChangedService.AddSensorValueAsync(new SensorValueChange
        {
            SensorId = request.SensorId,
            Total = request.Total,
            TotalWeight = request.TotalWeight,
            ReceivedAt = DateTime.Now
        });

        return Ok(new { success = true });
    }

    /// <summary>
    /// 获取货架结构
    /// </summary>
    [HttpGet("structure")]
    public async Task<IActionResult> GetStructure()
    {
        var structure = await _inventoryService.GetStructureAsync();
        return Ok(structure);
    }

    /// <summary>
    /// 根据传感器 ID 获取货位信息
    /// </summary>
    [HttpGet("weight/sensor/{sensorId}")]
    public async Task<IActionResult> GetWeightBySensor(string sensorId)
    {
        var weight = await _inventoryService.GetWeightBySensorAsync(sensorId);
        if (weight == null)
            return NotFound(new { message = "未找到对应货位" });

        return Ok(weight);
    }
}

public class UpdateWeightRequest
{
    public string SensorId { get; set; } = string.Empty;
    public int Total { get; set; }
    public decimal TotalWeight { get; set; }
}
