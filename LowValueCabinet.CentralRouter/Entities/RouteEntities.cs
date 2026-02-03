namespace LowValueCabinet.CentralRouter.Entities;

public class HostRoute
{
    public int Id { get; set; }
    public string HostIp { get; set; } = string.Empty;
    public string? HostName { get; set; }

    /// <summary>
    /// 最后一次心跳到达中央的时间（中央服务器时间）
    /// </summary>
    public DateTime? LastHeartbeatAt { get; set; }

    /// <summary>
    /// 最后一次注册到达中央的时间（中央服务器时间）
    /// </summary>
    public DateTime? LastRegisterAt { get; set; }

    public int TotalCabinets { get; set; }
    public int OnlineCabinets { get; set; }
    public int TotalSensors { get; set; }
    public int OnlineSensors { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public class SensorRoute
{
    public int Id { get; set; }
    public string SensorId { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string OwnerHostIp { get; set; } = string.Empty;
    public string? ActualHostIp { get; set; }
    public string? CabinetMac { get; set; }

    /// <summary>
    /// 由 OwnerHost 上报的设备在线状态
    /// </summary>
    public bool? OwnerOnline { get; set; }

    /// <summary>
    /// 由 OwnerHost 上报的最后活跃时间（OwnerHost 观测到的时间）
    /// </summary>
    public DateTime? OwnerLastSeenAt { get; set; }

    public DateTime? LastSeenAt { get; set; }
    public DateTime RegisteredAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public class CabinetRoute
{
    public int Id { get; set; }
    public string CabinetMac { get; set; } = string.Empty;
    public string OwnerHostIp { get; set; } = string.Empty;
    public string? ActualHostIp { get; set; }
    public string? Name { get; set; }

    /// <summary>
    /// 由 OwnerHost 上报的设备在线状态
    /// </summary>
    public bool? OwnerOnline { get; set; }

    /// <summary>
    /// 由 OwnerHost 上报的最后活跃时间（OwnerHost 观测到的时间）
    /// </summary>
    public DateTime? OwnerLastSeenAt { get; set; }

    public DateTime? LastSeenAt { get; set; }
    public DateTime RegisteredAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}
