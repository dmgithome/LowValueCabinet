namespace LowValueCabinet.Web.Models;

public class CentralRouterDashboardViewModel
{
    public string? ApiBaseUrl { get; set; }
    public string? Notice { get; set; }
    public string? Error { get; set; }

    public int HeartbeatIntervalSeconds { get; set; }
    public int HeartbeatTimeoutSeconds { get; set; }

    public List<HostRouteDto> Hosts { get; set; } = new();
    public List<CabinetRouteDto> Cabinets { get; set; } = new();
    public List<SensorRouteDto> Sensors { get; set; } = new();
}

public class HostRouteDto
{
    public string HostIp { get; set; } = string.Empty;
    public string? HostName { get; set; }
    public DateTime? LastHeartbeatAt { get; set; }
    public DateTime? LastRegisterAt { get; set; }
    public int TotalCabinets { get; set; }
    public int OnlineCabinets { get; set; }
    public int TotalSensors { get; set; }
    public int OnlineSensors { get; set; }
}

public class SensorRouteDto
{
    public string SensorId { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string OwnerHostIp { get; set; } = string.Empty;
    public string? ActualHostIp { get; set; }
    public string? CabinetMac { get; set; }
    public bool? OwnerOnline { get; set; }
    public DateTime? OwnerLastSeenAt { get; set; }
    public DateTime? LastSeenAt { get; set; }
}

public class CabinetRouteDto
{
    public string CabinetMac { get; set; } = string.Empty;
    public string OwnerHostIp { get; set; } = string.Empty;
    public string? ActualHostIp { get; set; }
    public string? Name { get; set; }
    public bool? OwnerOnline { get; set; }
    public DateTime? OwnerLastSeenAt { get; set; }
    public DateTime? LastSeenAt { get; set; }
}
