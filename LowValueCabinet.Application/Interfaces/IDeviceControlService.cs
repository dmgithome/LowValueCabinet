using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Inventory;

namespace LowValueCabinet.Application.Interfaces;

/// <summary>
/// 设备控制服务接口
/// 封装对货柜、货位的 MQTT 控制命令
/// </summary>
public interface IDeviceControlService
{
    // ========================================
    // 设备发现
    // ========================================

    /// <summary>
    /// 广播发现在线货柜
    /// 发送 getCabinetInfo 命令，设备回复后存入 DiscoveredDevices 表
    /// </summary>
    Task<Result> BroadcastDiscoverCabinetsAsync();

    /// <summary>
    /// 兼容发现在线货柜（仅 TopCommand）
    /// 用于老固件/混合现场，提高发现成功率与 IP 回填概率。
    /// 注意：该接口不应发送 Mesh 广播，避免与 Mesh 发现混淆。
    /// </summary>
    Task<Result> BroadcastDiscoverCabinetsCompatAsync();

    /// <summary>
    /// 获取已发现的设备列表
    /// </summary>
    Task<List<DiscoveredDevice>> GetDiscoveredDevicesAsync();

    /// <summary>
    /// 清空已发现的设备列表
    /// </summary>
    Task<Result> ClearDiscoveredDevicesAsync();

    /// <summary>
    /// 向指定货柜发送获取货位列表命令
    /// </summary>
    /// <param name="cabinetMac">货柜 MAC 地址</param>
    Task<Result> RequestWeightListAsync(string cabinetMac);

    /// <summary>
    /// 获取已发现的货位列表
    /// </summary>
    /// <param name="cabinetMac">货柜 MAC 地址</param>
    Task<List<DiscoveredWeight>> GetDiscoveredWeightsAsync(string cabinetMac);

    /// <summary>
    /// 清空已发现的货位列表
    /// </summary>
    /// <param name="cabinetMac">货柜 MAC 地址</param>
    Task<Result> ClearDiscoveredWeightsAsync(string? cabinetMac = null);

    // ========================================
    // 货位信息下发
    // ========================================

    /// <summary>
    /// 向货位下发绑定信息
    /// </summary>
    /// <param name="weight">货位</param>
    /// <param name="goods">商品</param>
    Task<Result> SendWeightBindingAsync(Weight weight, Goods goods);

    /// <summary>
    /// 向货位下发清空信息（解绑时使用）
    /// </summary>
    /// <param name="weight">货位</param>
    Task<Result> SendWeightClearAsync(Weight weight);

    /// <summary>
    /// 批量下发货位信息
    /// </summary>
    /// <param name="cabinetId">货柜 ID</param>
    Task<Result> SendAllWeightBindingsAsync(int cabinetId);

    // ========================================
    // 显示画面切换
    // ========================================

    /// <summary>
    /// 切换整柜显示画面
    /// 0=常规显示界面，1=参数显示界面
    /// </summary>
    /// <param name="cabinetId">货柜 ID</param>
    /// <param name="screenPage">显示页面编号</param>
    Task<Result> SetCabinetScreenAsync(int cabinetId, int screenPage);

    /// <summary>
    /// 切换单个货位显示画面
    /// 0=常规显示界面，1=参数显示界面
    /// </summary>
    /// <param name="weightId">货位 ID</param>
    /// <param name="screenPage">显示页面编号</param>
    Task<Result> SetWeightScreenAsync(int weightId, int screenPage);

    // ========================================
    // 背光控制
    // ========================================

    /// <summary>
    /// 设置单个货柜背光
    /// </summary>
    /// <param name="cabinetMac">货柜 MAC 地址</param>
    /// <param name="lightOn">是否开启背光</param>
    Task<Result> SetBackLightAsync(string cabinetMac, bool lightOn);

    /// <summary>
    /// 设置所有货柜背光
    /// </summary>
    /// <param name="lightOn">是否开启背光</param>
    Task<Result> SetAllBackLightAsync(bool lightOn);

    // ========================================
    // 货柜重启
    // ========================================

    /// <summary>
    /// 重启单个货柜
    /// </summary>
    /// <param name="cabinetMac">货柜 MAC 地址</param>
    Task<Result> RebootCabinetAsync(string cabinetMac);

    /// <summary>
    /// 重启所有货柜
    /// </summary>
    Task<Result> RebootAllCabinetsAsync();

    /// <summary>
    /// 重启单个货位（传感器）
    /// </summary>
    /// <param name="cabinetMac">货柜 MAC 地址</param>
    /// <param name="sensorId">传感器 ID</param>
    Task<Result> RebootWeightAsync(string cabinetMac, string sensorId);
}

/// <summary>
/// 发现的设备信息
/// </summary>
public class DiscoveredDevice
{
    public int Id { get; set; }
    public string Mac { get; set; } = string.Empty;
    public string? Ip { get; set; }
    public string? Name { get; set; }
    public int DeviceType { get; set; }
    public string? FirmwareVersion { get; set; }
    public DateTime DiscoveredAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 是否已被使用（已添加为货柜）
    /// </summary>
    public bool IsUsed { get; set; }
}

/// <summary>
/// 发现的货位信息
/// </summary>
public class DiscoveredWeight
{
    public int Id { get; set; }
    public string CabinetMac { get; set; } = string.Empty;
    public string SensorId { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? SubCode { get; set; }
    public string? FirmwareVersion { get; set; }
    public DateTime DiscoveredAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 是否已被使用（已添加为货位）
    /// </summary>
    public bool IsUsed { get; set; }
}
