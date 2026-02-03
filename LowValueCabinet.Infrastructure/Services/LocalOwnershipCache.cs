using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LowValueCabinet.Infrastructure.Services;

public class LocalOwnershipCache : ILocalOwnershipCache
{
    private readonly ILogger<LocalOwnershipCache> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private HashSet<string> _localSensorIds = new(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> _localCabinetMacs = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();

    public LocalOwnershipCache(
        ILogger<LocalOwnershipCache> logger,
        IServiceScopeFactory scopeFactory)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
    }

    public bool IsSensorLocal(string sensorId)
    {
        if (string.IsNullOrEmpty(sensorId))
            return false;

        lock (_lock)
        {
            return _localSensorIds.Contains(sensorId);
        }
    }

    public bool IsCabinetLocal(string cabinetMac)
    {
        if (string.IsNullOrEmpty(cabinetMac))
            return false;

        lock (_lock)
        {
            return _localCabinetMacs.Contains(cabinetMac);
        }
    }

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var sensorIds = await db.Weights
                .Where(w => !string.IsNullOrEmpty(w.SensorId))
                .Select(w => w.SensorId!)
                .ToListAsync(cancellationToken);

            var cabinetMacs = await db.Cabinets
                .Where(c => !string.IsNullOrEmpty(c.SdCode))
                .Select(c => c.SdCode!)
                .ToListAsync(cancellationToken);

            lock (_lock)
            {
                _localSensorIds = new HashSet<string>(sensorIds, StringComparer.OrdinalIgnoreCase);
                _localCabinetMacs = new HashSet<string>(cabinetMacs, StringComparer.OrdinalIgnoreCase);
            }

            _logger.LogDebug("本地归属缓存已刷新: {Sensors} sensors, {Cabinets} cabinets",
                sensorIds.Count, cabinetMacs.Count);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "刷新本地归属缓存失败");
        }
    }
}
