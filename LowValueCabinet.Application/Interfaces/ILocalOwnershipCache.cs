namespace LowValueCabinet.Application.Interfaces;

public interface ILocalOwnershipCache
{
    bool IsSensorLocal(string sensorId);
    bool IsCabinetLocal(string cabinetMac);
    Task RefreshAsync(CancellationToken cancellationToken = default);
}
