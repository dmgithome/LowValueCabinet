using LowValueCabinet.Domain.Common;

namespace LowValueCabinet.Application.Interfaces;

/// <summary>
/// 货位数量变化处理服务接口
/// 处理传感器上报的库存变化（带防抖），并驱动监控/补货等后续流程
/// </summary>
public interface IGoodsNumChangedService
{
    /// <summary>
    /// 添加传感器数值变化（带防抖处理）
    /// </summary>
    Task AddSensorValueAsync(SensorValueChange sensorValue);

    /// <summary>
    /// 获取待处理的变化数量
    /// </summary>
    int GetPendingCount();

    /// <summary>
    /// 清空所有待处理的变化
    /// </summary>
    void ClearAll();
}

/// <summary>
/// 传感器数值变化
/// </summary>
public class SensorValueChange
{
    /// <summary>
    /// 传感器 ID
    /// </summary>
    public string SensorId { get; set; } = string.Empty;

    /// <summary>
    /// 总重量（克）
    /// </summary>
    public decimal TotalWeight { get; set; }

    /// <summary>
    /// 商品数量
    /// </summary>
    public int Total { get; set; }

    /// <summary>
    /// 货柜 MAC 地址
    /// </summary>
    public string? CabinetMac { get; set; }

    /// <summary>
    /// 接收时间
    /// </summary>
    public DateTime ReceivedAt { get; set; } = DateTime.Now;
}
