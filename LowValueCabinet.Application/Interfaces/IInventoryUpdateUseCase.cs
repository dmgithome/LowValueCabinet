using LowValueCabinet.Domain.Common;

namespace LowValueCabinet.Application.Interfaces;

/// <summary>
/// 库存更新用例（唯一入口）
/// 处理一次“传感器上报库存快照”，并驱动监控/补货等后续流程
/// </summary>
public interface IInventoryUpdateUseCase
{
    Task<Result> HandleSensorSnapshotAsync(SensorValueChange sensorValue);
}

