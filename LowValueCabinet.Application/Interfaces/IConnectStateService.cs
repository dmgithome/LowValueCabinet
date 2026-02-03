using LowValueCabinet.Domain.Common;

namespace LowValueCabinet.Application.Interfaces;

/// <summary>
/// 连接状态服务接口
/// 管理货柜和货位的连接状态检测
/// </summary>
public interface IConnectStateService
{
    /// <summary>
    /// 执行一次连接状态检测
    /// </summary>
    Task<Result<ConnectStateCheckResult>> RunCheckOnceAsync();

    /// <summary>
    /// 获取货柜连接状态
    /// </summary>
    Task<IEnumerable<CabinetConnectState>> GetCabinetStatesAsync();

    /// <summary>
    /// 获取货位连接状态
    /// </summary>
    Task<IEnumerable<WeightConnectState>> GetWeightStatesAsync();

    /// <summary>
    /// 获取异常货柜列表
    /// </summary>
    Task<IEnumerable<CabinetConnectState>> GetAbnormalCabinetsAsync();

    /// <summary>
    /// 获取异常货位列表
    /// </summary>
    Task<IEnumerable<WeightConnectState>> GetAbnormalWeightsAsync();

    /// <summary>
    /// 更新货柜连接状态
    /// </summary>
    Task<Result> UpdateCabinetStateAsync(int cabinetId, string state);

    /// <summary>
    /// 更新货位连接状态
    /// </summary>
    Task<Result> UpdateWeightStateAsync(int weightId, string state);

    /// <summary>
    /// 根据货柜 MAC 标记为在线
    /// </summary>
    Task<Result> MarkCabinetOnlineByMacAsync(string cabinetMac);

    /// <summary>
    /// 根据传感器 ID 标记为在线
    /// </summary>
    Task<Result> MarkWeightOnlineBySensorIdAsync(string sensorId);
}

/// <summary>
/// 连接状态检测结果
/// </summary>
public class ConnectStateCheckResult
{
    public int TotalCabinets { get; set; }
    public int OnlineCabinets { get; set; }
    public int OfflineCabinets { get; set; }
    public int TotalWeights { get; set; }
    public int OnlineWeights { get; set; }
    public int OfflineWeights { get; set; }
    public DateTime CheckTime { get; set; } = DateTime.Now;
}

/// <summary>
/// 货柜连接状态
/// </summary>
public class CabinetConnectState
{
    public int CabinetId { get; set; }
    public string? CabinetName { get; set; }
    public string? CabinetGroupName { get; set; }
    public string? SdCode { get; set; }
    public string State { get; set; } = "正常";
    public DateTime? LastCheckTime { get; set; }
}

/// <summary>
/// 货位连接状态
/// </summary>
public class WeightConnectState
{
    public int WeightId { get; set; }
    public string? WeightName { get; set; }
    public string? CabinetName { get; set; }
    public string? SensorId { get; set; }
    public string State { get; set; } = "正常";
    public DateTime? LastCheckTime { get; set; }
}
