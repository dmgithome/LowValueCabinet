namespace LowValueCabinet.Domain.Entities.Device;

/// <summary>
/// 邻居主机（网络发现）
/// </summary>
public class NeighborHost
{
    public int Id { get; set; }

    /// <summary>
    /// IP 地址
    /// </summary>
    public string? Ip { get; set; }

    /// <summary>
    /// MAC 地址
    /// </summary>
    public string? Mac { get; set; }

    /// <summary>
    /// 主机名
    /// </summary>
    public string? HostName { get; set; }

    /// <summary>
    /// 发现时间
    /// </summary>
    public DateTime DiscoveredAt { get; set; } = DateTime.Now;
}

/// <summary>
/// 邻居传感器（发现的货位）
/// </summary>
public class NeighborSensor
{
    public int Id { get; set; }

    /// <summary>
    /// 传感器 ID
    /// </summary>
    public string? SensorId { get; set; }

    /// <summary>
    /// 柜体 MAC
    /// </summary>
    public string? CabinetMac { get; set; }

    /// <summary>
    /// 货位名称
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// 绑定的商品编码
    /// </summary>
    public string? SubCode { get; set; }

    /// <summary>
    /// 固件版本
    /// </summary>
    public string? FirmwareVersion { get; set; }

    /// <summary>
    /// 发现时间
    /// </summary>
    public DateTime DiscoveredAt { get; set; } = DateTime.Now;
}

/// <summary>
/// 已发送的 MAC 和 IP 映射（发现的货柜）
/// </summary>
public class SendedMacAndIp
{
    public int Id { get; set; }

    /// <summary>
    /// MAC 地址
    /// </summary>
    public string? Mac { get; set; }

    /// <summary>
    /// IP 地址
    /// </summary>
    public string? Ip { get; set; }

    /// <summary>
    /// 设备名称
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// 设备类型
    /// </summary>
    public int DeviceType { get; set; }

    /// <summary>
    /// 固件版本
    /// </summary>
    public string? FirmwareVersion { get; set; }

    /// <summary>
    /// 发送时间
    /// </summary>
    public DateTime SentAt { get; set; } = DateTime.Now;
}
