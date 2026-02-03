using LowValueCabinet.CentralRouter.Data;
using LowValueCabinet.CentralRouter.Entities;
using LowValueCabinet.CentralRouter.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LowValueCabinet.CentralRouter.Endpoints;

public static class RoutesEndpoints
{
    public static void MapRoutesEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/routes");

        group.MapPost("/register", RegisterAsync);
        group.MapPost("/heartbeat", HeartbeatAsync);
        group.MapGet("/sync", SyncAsync);
        group.MapGet("/hosts", GetHostsAsync);
        group.MapGet("/sensors", GetSensorsAsync);
        group.MapGet("/cabinets", GetCabinetsAsync);
    }

    private static bool ValidateApiKey(HttpContext context, IOptions<ApiAuthOptions> authOptions)
    {
        var configuredKey = authOptions.Value.ApiKey;
        if (string.IsNullOrEmpty(configuredKey))
            return true;

        var providedKey = context.Request.Headers["X-Api-Key"].FirstOrDefault();
        return !string.IsNullOrEmpty(providedKey) && providedKey == configuredKey;
    }

    private static async Task<IResult> RegisterAsync(
        HttpContext context,
        RegisterRequest request,
        RouterDbContext db,
        IOptions<ApiAuthOptions> authOptions)
    {
        if (!ValidateApiKey(context, authOptions))
        {
            return Results.Unauthorized();
        }

        if (string.IsNullOrEmpty(request.HostIp))
        {
            return Results.BadRequest("HostIp 不能为空");
        }

        var now = DateTime.Now;

        var host = await db.HostRoutes.FirstOrDefaultAsync(h => h.HostIp == request.HostIp);
        if (host == null)
        {
            host = new HostRoute
            {
                HostIp = request.HostIp,
                HostName = request.HostName,
                LastRegisterAt = now,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.HostRoutes.Add(host);
        }
        else
        {
            host.HostName = request.HostName ?? host.HostName;
            host.LastRegisterAt = now;
            host.UpdatedAt = now;
        }

        var sensorsRegistered = 0;
        var cabinetsRegistered = 0;
        var conflictCount = 0;

        var sensorIds = request.Sensors
            .Where(s => !string.IsNullOrEmpty(s.SensorId))
            .Select(s => s.SensorId)
            .Distinct()
            .ToList();

        var existingSensors = sensorIds.Count == 0
            ? new Dictionary<string, SensorRoute>()
            : await db.SensorRoutes
                .Where(r => sensorIds.Contains(r.SensorId))
                .ToDictionaryAsync(r => r.SensorId);

        foreach (var sensor in request.Sensors)
        {
            if (string.IsNullOrEmpty(sensor.SensorId))
                continue;

            existingSensors.TryGetValue(sensor.SensorId, out var existing);
            if (existing == null)
            {
                db.SensorRoutes.Add(new SensorRoute
                {
                    SensorId = sensor.SensorId,
                    Name = sensor.Name,
                    OwnerHostIp = request.HostIp,
                    CabinetMac = sensor.CabinetMac,
                    RegisteredAt = now,
                    UpdatedAt = now
                });
                sensorsRegistered++;
            }
            else if (existing.OwnerHostIp == request.HostIp)
            {
                existing.Name = sensor.Name ?? existing.Name;
                existing.CabinetMac = sensor.CabinetMac;
                existing.UpdatedAt = now;
            }
            else
            {
                conflictCount++;
            }
        }

        var cabinetMacs = request.Cabinets
            .Where(c => !string.IsNullOrEmpty(c.CabinetMac))
            .Select(c => c.CabinetMac)
            .Distinct()
            .ToList();

        var existingCabinets = cabinetMacs.Count == 0
            ? new Dictionary<string, CabinetRoute>()
            : await db.CabinetRoutes
                .Where(r => cabinetMacs.Contains(r.CabinetMac))
                .ToDictionaryAsync(r => r.CabinetMac);

        foreach (var cabinet in request.Cabinets)
        {
            if (string.IsNullOrEmpty(cabinet.CabinetMac))
                continue;

            existingCabinets.TryGetValue(cabinet.CabinetMac, out var existing);
            if (existing == null)
            {
                db.CabinetRoutes.Add(new CabinetRoute
                {
                    CabinetMac = cabinet.CabinetMac,
                    OwnerHostIp = request.HostIp,
                    Name = cabinet.Name,
                    RegisteredAt = now,
                    UpdatedAt = now
                });
                cabinetsRegistered++;
            }
            else if (existing.OwnerHostIp == request.HostIp)
            {
                existing.Name = cabinet.Name;
                existing.UpdatedAt = now;
            }
            else
            {
                conflictCount++;
            }
        }

        host.TotalCabinets = request.Cabinets.Count(c => !string.IsNullOrEmpty(c.CabinetMac));
        host.TotalSensors = request.Sensors.Count(s => !string.IsNullOrEmpty(s.SensorId));
        host.UpdatedAt = now;

        await db.SaveChangesAsync();

        return Results.Ok(new RegisterResponse
        {
            SensorsRegistered = sensorsRegistered,
            CabinetsRegistered = cabinetsRegistered,
            ConflictCount = conflictCount
        });
    }

    private static async Task<IResult> HeartbeatAsync(
        HttpContext context,
        HeartbeatRequest request,
        RouterDbContext db,
        IOptions<ApiAuthOptions> authOptions)
    {
        if (!ValidateApiKey(context, authOptions))
        {
            return Results.Unauthorized();
        }

        if (string.IsNullOrEmpty(request.HostIp))
        {
            return Results.BadRequest("HostIp 不能为空");
        }

        var now = DateTime.Now;

        var host = await db.HostRoutes.FirstOrDefaultAsync(h => h.HostIp == request.HostIp);
        if (host == null)
        {
            host = new HostRoute
            {
                HostIp = request.HostIp,
                HostName = request.HostName,
                LastHeartbeatAt = now,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.HostRoutes.Add(host);
        }
        else
        {
            host.HostName = request.HostName ?? host.HostName;
            host.LastHeartbeatAt = now;
            host.UpdatedAt = now;
        }

        var sensorsUpdated = 0;
        var cabinetsUpdated = 0;
        var conflictCount = 0;

        var cabinetMacs = request.Cabinets
            .Where(c => !string.IsNullOrEmpty(c.CabinetMac))
            .Select(c => c.CabinetMac)
            .Distinct()
            .ToList();

        var existingCabinets = cabinetMacs.Count == 0
            ? new Dictionary<string, CabinetRoute>()
            : await db.CabinetRoutes
                .Where(r => cabinetMacs.Contains(r.CabinetMac))
                .ToDictionaryAsync(r => r.CabinetMac);

        foreach (var cabinet in request.Cabinets)
        {
            if (string.IsNullOrEmpty(cabinet.CabinetMac))
                continue;

            existingCabinets.TryGetValue(cabinet.CabinetMac, out var existing);
            if (existing == null)
            {
                db.CabinetRoutes.Add(new CabinetRoute
                {
                    CabinetMac = cabinet.CabinetMac,
                    OwnerHostIp = request.HostIp,
                    Name = cabinet.Name,
                    OwnerOnline = cabinet.IsOnline,
                    OwnerLastSeenAt = cabinet.LastSeenAt,
                    RegisteredAt = now,
                    UpdatedAt = now
                });
                cabinetsUpdated++;
                continue;
            }

            if (existing.OwnerHostIp != request.HostIp)
            {
                conflictCount++;
                continue;
            }

            existing.Name = cabinet.Name ?? existing.Name;
            existing.OwnerOnline = cabinet.IsOnline;
            existing.OwnerLastSeenAt = cabinet.LastSeenAt;
            existing.UpdatedAt = now;
            cabinetsUpdated++;
        }

        var sensorIds = request.Sensors
            .Where(s => !string.IsNullOrEmpty(s.SensorId))
            .Select(s => s.SensorId)
            .Distinct()
            .ToList();

        var existingSensors = sensorIds.Count == 0
            ? new Dictionary<string, SensorRoute>()
            : await db.SensorRoutes
                .Where(r => sensorIds.Contains(r.SensorId))
                .ToDictionaryAsync(r => r.SensorId);

        foreach (var sensor in request.Sensors)
        {
            if (string.IsNullOrEmpty(sensor.SensorId))
                continue;

            existingSensors.TryGetValue(sensor.SensorId, out var existing);
            if (existing == null)
            {
                db.SensorRoutes.Add(new SensorRoute
                {
                    SensorId = sensor.SensorId,
                    Name = sensor.Name,
                    OwnerHostIp = request.HostIp,
                    CabinetMac = sensor.CabinetMac,
                    OwnerOnline = sensor.IsOnline,
                    OwnerLastSeenAt = sensor.LastSeenAt,
                    RegisteredAt = now,
                    UpdatedAt = now
                });
                sensorsUpdated++;
                continue;
            }

            if (existing.OwnerHostIp != request.HostIp)
            {
                conflictCount++;
                continue;
            }

            existing.Name = sensor.Name ?? existing.Name;
            existing.CabinetMac = sensor.CabinetMac ?? existing.CabinetMac;
            existing.OwnerOnline = sensor.IsOnline;
            existing.OwnerLastSeenAt = sensor.LastSeenAt;
            existing.UpdatedAt = now;
            sensorsUpdated++;
        }

        host.TotalCabinets = request.Cabinets.Count(c => !string.IsNullOrEmpty(c.CabinetMac));
        host.OnlineCabinets = request.Cabinets.Count(c => !string.IsNullOrEmpty(c.CabinetMac) && c.IsOnline);
        host.TotalSensors = request.Sensors.Count(s => !string.IsNullOrEmpty(s.SensorId));
        host.OnlineSensors = request.Sensors.Count(s => !string.IsNullOrEmpty(s.SensorId) && s.IsOnline);
        host.UpdatedAt = now;

        await db.SaveChangesAsync();

        return Results.Ok(new HeartbeatResponse
        {
            SensorsUpdated = sensorsUpdated,
            CabinetsUpdated = cabinetsUpdated,
            ConflictCount = conflictCount
        });
    }

    private static async Task<IResult> SyncAsync(
        HttpContext context,
        string? hostIp,
        RouterDbContext db,
        IOptions<ApiAuthOptions> authOptions)
    {
        if (!ValidateApiKey(context, authOptions))
        {
            return Results.Unauthorized();
        }
        var sensorsQuery = db.SensorRoutes.AsQueryable();
        var cabinetsQuery = db.CabinetRoutes.AsQueryable();

        if (!string.IsNullOrEmpty(hostIp))
        {
            sensorsQuery = sensorsQuery.Where(r =>
                r.OwnerHostIp == hostIp ||
                (r.ActualHostIp != null && r.ActualHostIp != r.OwnerHostIp));

            cabinetsQuery = cabinetsQuery.Where(r =>
                r.OwnerHostIp == hostIp ||
                (r.ActualHostIp != null && r.ActualHostIp != r.OwnerHostIp));
        }

        var sensors = await sensorsQuery.Select(r => new SensorRouteDto
        {
            SensorId = r.SensorId,
            OwnerHostIp = r.OwnerHostIp,
            ActualHostIp = r.ActualHostIp
        }).ToListAsync();

        var cabinets = await cabinetsQuery.Select(r => new CabinetRouteDto
        {
            CabinetMac = r.CabinetMac,
            OwnerHostIp = r.OwnerHostIp,
            ActualHostIp = r.ActualHostIp
        }).ToListAsync();

        return Results.Ok(new SyncResponse
        {
            Sensors = sensors,
            Cabinets = cabinets
        });
    }

    private static async Task<IResult> GetSensorsAsync(RouterDbContext db)
    {
        var sensors = await db.SensorRoutes
            .OrderBy(r => r.OwnerHostIp)
            .ThenBy(r => r.SensorId)
            .ToListAsync();

        return Results.Ok(sensors);
    }

    private static async Task<IResult> GetHostsAsync(RouterDbContext db)
    {
        var hosts = await db.HostRoutes
            .OrderBy(h => h.HostIp)
            .ToListAsync();

        return Results.Ok(hosts);
    }

    private static async Task<IResult> GetCabinetsAsync(RouterDbContext db)
    {
        var cabinets = await db.CabinetRoutes
            .OrderBy(r => r.OwnerHostIp)
            .ThenBy(r => r.CabinetMac)
            .ToListAsync();

        return Results.Ok(cabinets);
    }
}
