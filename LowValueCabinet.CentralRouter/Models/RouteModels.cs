namespace LowValueCabinet.CentralRouter.Models;

public class RegisterRequest
{
    public string HostIp { get; set; } = string.Empty;
    public string? HostName { get; set; }
    public List<SensorInfo> Sensors { get; set; } = new();
    public List<CabinetInfo> Cabinets { get; set; } = new();
}

public class SensorInfo
{
    public string SensorId { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? CabinetMac { get; set; }
}

public class CabinetInfo
{
    public string CabinetMac { get; set; } = string.Empty;
    public string? Name { get; set; }
}

public class RegisterResponse
{
    public int SensorsRegistered { get; set; }
    public int CabinetsRegistered { get; set; }
    public int ConflictCount { get; set; }
}

public class SyncResponse
{
    public List<SensorRouteDto> Sensors { get; set; } = new();
    public List<CabinetRouteDto> Cabinets { get; set; } = new();
}

public class HeartbeatRequest
{
    public string HostIp { get; set; } = string.Empty;
    public string? HostName { get; set; }

    /// <summary>
    /// 心跳发送时间（由上报方填写）
    /// </summary>
    public DateTime SentAt { get; set; } = DateTime.Now;

    public List<SensorHeartbeatItem> Sensors { get; set; } = new();
    public List<CabinetHeartbeatItem> Cabinets { get; set; } = new();
}

public class SensorHeartbeatItem
{
    public string SensorId { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? CabinetMac { get; set; }
    public bool IsOnline { get; set; }
    public DateTime? LastSeenAt { get; set; }
}

public class CabinetHeartbeatItem
{
    public string CabinetMac { get; set; } = string.Empty;
    public string? Name { get; set; }
    public bool IsOnline { get; set; }
    public DateTime? LastSeenAt { get; set; }
}

public class HeartbeatResponse
{
    public int SensorsUpdated { get; set; }
    public int CabinetsUpdated { get; set; }
    public int ConflictCount { get; set; }
}

public class SensorRouteDto
{
    public string SensorId { get; set; } = string.Empty;
    public string OwnerHostIp { get; set; } = string.Empty;
    public string? ActualHostIp { get; set; }
}

public class CabinetRouteDto
{
    public string CabinetMac { get; set; } = string.Empty;
    public string OwnerHostIp { get; set; } = string.Empty;
    public string? ActualHostIp { get; set; }
}
