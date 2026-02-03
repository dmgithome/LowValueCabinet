namespace LowValueCabinet.Application.Interfaces;

public interface IRouteCacheService
{
    Task<string?> GetSensorActualHostAsync(string sensorId);
    Task<string?> GetCabinetActualHostAsync(string cabinetMac);
    Task RefreshCacheAsync(CancellationToken cancellationToken = default);
    void UpdateSensorActualHost(string sensorId, string actualHostIp);
    void UpdateCabinetActualHost(string cabinetMac, string actualHostIp);
}
