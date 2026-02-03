using System.Collections.Concurrent;

namespace LowValueCabinet.Infrastructure.Services;

/// <summary>
/// 设备活跃时间追踪（内存态）
/// 用于中央心跳上报：避免每条 MQTT 消息都写 SQLite 造成写锁争用。
/// </summary>
public class DeviceActivityTracker
{
    private readonly ConcurrentDictionary<string, DateTime> _sensorLastSeen =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly ConcurrentDictionary<string, DateTime> _cabinetLastSeen =
        new(StringComparer.OrdinalIgnoreCase);

    public void MarkSensorSeen(string sensorId, DateTime? seenAt = null)
    {
        if (string.IsNullOrWhiteSpace(sensorId))
        {
            return;
        }

        _sensorLastSeen[sensorId] = seenAt ?? DateTime.Now;
    }

    public void MarkCabinetSeen(string cabinetMac, DateTime? seenAt = null)
    {
        if (string.IsNullOrWhiteSpace(cabinetMac))
        {
            return;
        }

        _cabinetLastSeen[cabinetMac] = seenAt ?? DateTime.Now;
    }

    public bool TryGetSensorLastSeen(string sensorId, out DateTime lastSeenAt)
    {
        if (string.IsNullOrWhiteSpace(sensorId))
        {
            lastSeenAt = default;
            return false;
        }

        return _sensorLastSeen.TryGetValue(sensorId, out lastSeenAt);
    }

    public bool TryGetCabinetLastSeen(string cabinetMac, out DateTime lastSeenAt)
    {
        if (string.IsNullOrWhiteSpace(cabinetMac))
        {
            lastSeenAt = default;
            return false;
        }

        return _cabinetLastSeen.TryGetValue(cabinetMac, out lastSeenAt);
    }
}

