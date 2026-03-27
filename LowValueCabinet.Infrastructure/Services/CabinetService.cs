using LowValueCabinet.Application.Common;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Inventory;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LowValueCabinet.Infrastructure.Services;

/// <summary>
/// 货柜管理服务实现
/// </summary>
public class CabinetService : ICabinetService
{
    private readonly AppDbContext _context;
    private readonly ILogger<CabinetService> _logger;
    private readonly IMonitoringPoolService _monitoringPoolService;
    private readonly IDeviceControlService _deviceControlService;
    private readonly ISpdService _spdService;
    private readonly ILocalOwnershipCache _ownershipCache;

    public CabinetService(
        AppDbContext context,
        ILogger<CabinetService> logger,
        IMonitoringPoolService monitoringPoolService,
        IDeviceControlService deviceControlService,
        ISpdService spdService,
        ILocalOwnershipCache ownershipCache)
    {
        _context = context;
        _logger = logger;
        _monitoringPoolService = monitoringPoolService;
        _deviceControlService = deviceControlService;
        _spdService = spdService;
        _ownershipCache = ownershipCache;
    }

    private async Task<string> ResolveSdIpAsync()
    {
        var settings = await _context.MqttSettings.AsNoTracking().FirstOrDefaultAsync();
        return string.IsNullOrWhiteSpace(settings?.LocalHostIp) ? "127.0.0.1" : settings!.LocalHostIp!;
    }

    private const int SpdDeviceTypeLowValueCabinet = 2;

    // ========================================
    // 货架组管理
    // ========================================

    public async Task<PagedResult<CabinetGroup>> GetCabinetGroupsAsync(int pageIndex = 1, int pageSize = 20)
    {
        var query = _context.CabinetGroups.AsQueryable();
        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(g => g.Name)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<CabinetGroup>(items, totalCount, pageIndex, pageSize);
    }

    public async Task<CabinetGroup?> GetCabinetGroupByIdAsync(int id)
    {
        return await _context.CabinetGroups
            .Include(g => g.Cabinets)
            .FirstOrDefaultAsync(g => g.Id == id);
    }

    public async Task<Result<CabinetGroup>> CreateCabinetGroupAsync(CabinetGroup group)
    {
        group.CreatedAt = DateTime.Now;
        group.UpdatedAt = DateTime.Now;

        // 与耗材屋(hcw)逻辑一致：如果创建时就选择了仓库，则先在 SPD 侧完成绑定。
        // 失败则直接返回失败，不落本地绑定信息，避免“本地显示已绑定但 SPD 未绑定”。
        if (group.RpId > 0)
        {
            var sdIp = await ResolveSdIpAsync();
            var rpName = group.BindRepName ?? string.Empty;
            var bindResult = await _spdService.BindRepositoryAsync(
                group.RpId,
                sdCode: group.RpId.ToString(),
                sdIp: sdIp,
                sdType: SpdDeviceTypeLowValueCabinet,
                rpName: rpName);

            if (!bindResult.IsSuccess)
            {
                return Result.Failure<CabinetGroup>($"绑定仓库失败: {bindResult.ErrorMessage}");
            }
        }

        _context.CabinetGroups.Add(group);
        await _context.SaveChangesAsync();

        _logger.LogInformation("创建货架组: {Name}", group.Name);
        return Result.Success(group);
    }

    public async Task<Result> UpdateCabinetGroupAsync(CabinetGroup group)
    {
        var existing = await _context.CabinetGroups.FindAsync(group.Id);
        if (existing == null)
            return Result.Failure("货架组不存在");

        // 与耗材屋(hcw)逻辑一致：
        // - RpId 发生变更时：先解绑旧仓库（成功后立刻清空本地绑定并落库），再绑定新仓库
        // - 如果绑定新仓库失败：整体返回失败，但本地会保持“已解绑”的状态（与 SPD 一致）
        if (existing.RpId != group.RpId)
        {
            var oldRpId = existing.RpId;
            var newRpId = group.RpId;

            if (oldRpId > 0)
            {
                var unbindResult = await _spdService.UnbindRepositoryAsync(oldRpId.ToString());
                if (!unbindResult.IsSuccess)
                    return Result.Failure($"解绑仓库失败: {unbindResult.ErrorMessage}");

                existing.RpId = 0;
                existing.BindRepName = null;
                existing.UpdatedAt = DateTime.Now;
                await _context.SaveChangesAsync();
            }

            if (newRpId > 0)
            {
                var sdIp = await ResolveSdIpAsync();
                var rpName = group.BindRepName ?? string.Empty;
                var bindResult = await _spdService.BindRepositoryAsync(
                    newRpId,
                    sdCode: newRpId.ToString(),
                    sdIp: sdIp,
                    sdType: SpdDeviceTypeLowValueCabinet,
                    rpName: rpName);

                if (!bindResult.IsSuccess)
                    return Result.Failure($"绑定仓库失败: {bindResult.ErrorMessage}");
            }
        }

        existing.Name = group.Name;
        existing.Code = group.Code;
        existing.RpId = group.RpId;
        existing.BindRepName = group.BindRepName;
        existing.Location = group.Location;
        existing.DepName = group.DepName;
        existing.DepLocation = group.DepLocation;
        existing.IsActive = group.IsActive;
        existing.UpdatedAt = DateTime.Now;
        existing.UpdatedBy = group.UpdatedBy;

        await _context.SaveChangesAsync();

        _logger.LogInformation("更新货架组: {Name}", group.Name);
        return Result.Success();
    }

    public async Task<Result> DeleteCabinetGroupAsync(int id)
    {
        var group = await _context.CabinetGroups
            .Include(g => g.Cabinets)
            .FirstOrDefaultAsync(g => g.Id == id);

        if (group == null)
            return Result.Failure("货架组不存在");

        if (group.Cabinets.Any())
            return Result.Failure("货架组下存在货柜，无法删除");

        // 与耗材屋(hcw)逻辑一致：删除前尝试解绑（失败不阻塞删除）
        if (group.RpId > 0)
        {
            try
            {
                await _spdService.UnbindRepositoryAsync(group.RpId.ToString());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "删除货架组前解绑 SPD 仓库异常: CabinetGroupId={Id}, RpId={RpId}", group.Id, group.RpId);
            }
        }

        _context.CabinetGroups.Remove(group);
        await _context.SaveChangesAsync();

        _logger.LogInformation("删除货架组: {Name}", group.Name);
        return Result.Success();
    }

    // ========================================
    // 货柜管理
    // ========================================

    public async Task<PagedResult<Cabinet>> GetCabinetsAsync(int? cabinetGroupId = null, int pageIndex = 1, int pageSize = 20)
    {
        var query = _context.Cabinets.Include(c => c.CabinetGroup).AsQueryable();

        if (cabinetGroupId.HasValue)
            query = query.Where(c => c.CabinetGroupId == cabinetGroupId.Value);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(c => c.CabinetGroupId)
            .ThenBy(c => c.Name)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<Cabinet>(items, totalCount, pageIndex, pageSize);
    }

    public async Task<Cabinet?> GetCabinetByIdAsync(int id)
    {
        return await _context.Cabinets
            .Include(c => c.CabinetGroup)
            .Include(c => c.Weights)
            .FirstOrDefaultAsync(c => c.Id == id);
    }

    public async Task<Result<Cabinet>> CreateCabinetAsync(Cabinet cabinet)
    {
        var groupExists = await _context.CabinetGroups.AnyAsync(g => g.Id == cabinet.CabinetGroupId);
        if (!groupExists)
            return Result.Failure<Cabinet>("货架组不存在");

        cabinet.CreatedAt = DateTime.Now;
        cabinet.UpdatedAt = DateTime.Now;

        _context.Cabinets.Add(cabinet);
        await _context.SaveChangesAsync();
        await RefreshOwnershipCacheAsync();

        _logger.LogInformation("创建货柜: {Name}", cabinet.Name);
        return Result.Success(cabinet);
    }

    public async Task<Result> UpdateCabinetAsync(Cabinet cabinet)
    {
        var existing = await _context.Cabinets.FindAsync(cabinet.Id);
        if (existing == null)
            return Result.Failure("货柜不存在");

        existing.Name = cabinet.Name;
        existing.SdCode = cabinet.SdCode;
        existing.SdIp = cabinet.SdIp;
        existing.SdType = cabinet.SdType;
        existing.BroadcastMac = cabinet.BroadcastMac;
        existing.Desc = cabinet.Desc;
        existing.UpdatedAt = DateTime.Now;
        existing.UpdatedBy = cabinet.UpdatedBy;

        await _context.SaveChangesAsync();
        await RefreshOwnershipCacheAsync();

        _logger.LogInformation("更新货柜: {Name}", cabinet.Name);
        return Result.Success();
    }

    public async Task<Result> DeleteCabinetAsync(int id)
    {
        var cabinet = await _context.Cabinets
            .Include(c => c.Weights)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (cabinet == null)
            return Result.Failure("货柜不存在");

        if (cabinet.Weights.Any())
            return Result.Failure("货柜下存在货位，无法删除");

        _context.Cabinets.Remove(cabinet);
        await _context.SaveChangesAsync();
        await RefreshOwnershipCacheAsync();

        _logger.LogInformation("删除货柜: {Name}", cabinet.Name);
        return Result.Success();
    }

    // ========================================
    // 货位管理
    // ========================================

    public async Task<PagedResult<Weight>> GetWeightsAsync(int? cabinetId = null, string? subCode = null, int pageIndex = 1, int pageSize = 20)
    {
        var query = _context.Weights
            .Include(w => w.Cabinet)
            .ThenInclude(c => c!.CabinetGroup)
            .AsQueryable();

        if (cabinetId.HasValue)
            query = query.Where(w => w.CabinetId == cabinetId.Value);

        if (!string.IsNullOrEmpty(subCode))
            query = query.Where(w => w.SubCode == subCode);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(w => w.CabinetId)
            .ThenBy(w => w.Name)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<Weight>(items, totalCount, pageIndex, pageSize);
    }

    public async Task<Weight?> GetWeightByIdAsync(int id)
    {
        return await _context.Weights
            .Include(w => w.Cabinet)
            .ThenInclude(c => c!.CabinetGroup)
            .FirstOrDefaultAsync(w => w.Id == id);
    }

    public async Task<Result<Weight>> CreateWeightAsync(Weight weight)
    {
        var cabinetExists = await _context.Cabinets.AnyAsync(c => c.Id == weight.CabinetId);
        if (!cabinetExists)
            return Result.Failure<Weight>("货柜不存在");

        if (!TextRules.TryNormalizeMac(weight.SensorId, out var normalizedSensorId))
        {
            return Result.Failure<Weight>("传感器ID必须是标准MAC格式（AA:BB:CC:DD:EE:FF）");
        }

        if (!string.IsNullOrWhiteSpace(normalizedSensorId)
            && await _context.Weights.AnyAsync(w => w.SensorId == normalizedSensorId))
        {
            return Result.Failure<Weight>("传感器ID已存在，传感器ID具有唯一性，请检查后再试");
        }

        weight.SensorId = normalizedSensorId;
        weight.Name = TextRules.NormalizeWeightName(weight.Name, normalizedSensorId);
        weight.CreatedAt = DateTime.Now;
        weight.UpdatedAt = DateTime.Now;

        _context.Weights.Add(weight);
        await _context.SaveChangesAsync();
        await RefreshOwnershipCacheAsync();

        _logger.LogInformation("创建货位: {Name}", weight.Name);
        return Result.Success(weight);
    }

    public async Task<Result> UpdateWeightAsync(Weight weight)
    {
        var existing = await _context.Weights.FindAsync(weight.Id);
        if (existing == null)
            return Result.Failure("货位不存在");

        if (!TextRules.TryNormalizeMac(weight.SensorId, out var normalizedSensorId))
        {
            return Result.Failure("传感器ID必须是标准MAC格式（AA:BB:CC:DD:EE:FF）");
        }

        if (!string.IsNullOrWhiteSpace(normalizedSensorId)
            && await _context.Weights.AnyAsync(w => w.Id != weight.Id && w.SensorId == normalizedSensorId))
        {
            return Result.Failure("传感器ID已存在，传感器ID具有唯一性，请检查后再试");
        }

        var normalizedName = TextRules.NormalizeWeightName(weight.Name, normalizedSensorId);

        existing.Name = normalizedName;
        existing.SensorId = normalizedSensorId;
        existing.SensorThreshold = weight.SensorThreshold;
        existing.Offset = weight.Offset;
        existing.Scale = weight.Scale;
        existing.UnitWeight = weight.UnitWeight;
        existing.WarnLimit = weight.WarnLimit;
        existing.NeedNumber = weight.NeedNumber;
        existing.State = weight.State;
        existing.ShowScreen = weight.ShowScreen;
        existing.Desc = weight.Desc;
        existing.UpdatedAt = DateTime.Now;

        await _context.SaveChangesAsync();
        await RefreshOwnershipCacheAsync();

        _logger.LogInformation("更新货位: {Name}", normalizedName);
        return Result.Success();
    }

    public async Task<Result> DeleteWeightAsync(int id)
    {
        var weight = await _context.Weights.FindAsync(id);
        if (weight == null)
            return Result.Failure("货位不存在");

        _context.Weights.Remove(weight);
        await _context.SaveChangesAsync();
        await RefreshOwnershipCacheAsync();

        _logger.LogInformation("删除货位: {Name}", weight.Name);
        return Result.Success();
    }

    public async Task<Result> EditWeightBindingAsync(int weightId, string? newSubCode)
    {
        var weight = await _context.Weights
            .Include(w => w.Cabinet)
            .ThenInclude(c => c!.CabinetGroup)
            .FirstOrDefaultAsync(w => w.Id == weightId);

        if (weight == null)
            return Result.Failure("货位不存在");

        var oldSubCode = weight.SubCode;
        var normalizedOldSubCode = SubCodeRules.Normalize(oldSubCode);
        var normalizedNewSubCode = SubCodeRules.Normalize(newSubCode);
        var isUnbind = normalizedNewSubCode == null;
        var isBind = !isUnbind && normalizedOldSubCode == null;
        var isRebind = !isUnbind && !isBind && normalizedOldSubCode != normalizedNewSubCode;

        // 绑定/重绑时校验商品是否存在且启用
        if (!isUnbind)
        {
            var goods = await _context.Goods.FirstOrDefaultAsync(g => g.SubCode == normalizedNewSubCode);
            if (goods == null)
                return Result.Failure($"商品编码 {normalizedNewSubCode} 不存在");
            if (!goods.IsEnabled)
                return Result.Failure($"商品 {goods.Name} 已停用，无法绑定");

            // 同步单位重量
            if (goods.UnitWeight > 0)
                weight.UnitWeight = goods.UnitWeight;
        }

        // 更新货位
        weight.SubCode = isUnbind ? null : normalizedNewSubCode;
        weight.UpdatedAt = DateTime.Now;

        if (isUnbind)
        {
            weight.Total = 0;
            weight.WarnLimit = 0;
            weight.NeedNumber = 0;
        }

        await _context.SaveChangesAsync();

        var action = isBind ? "绑定" : (isRebind ? "重绑" : "解绑");
        _logger.LogInformation("货位 {WeightName} {Action}: {OldSubCode} -> {NewSubCode}",
            weight.Name, action, normalizedOldSubCode ?? "空", normalizedNewSubCode ?? "空");

        // 接入监控池服务
        if (weight.Cabinet?.CabinetGroupId > 0)
        {
            // 绑定/重绑时确保监控项存在
            if (!isUnbind && normalizedNewSubCode != null)
                await _monitoringPoolService.EnsureMonitoringItemAsync(weight.Cabinet.CabinetGroupId, normalizedNewSubCode);

            // 解绑/重绑时检查是否需要停用旧监控项
            if (normalizedOldSubCode != null)
            {
                var stillHasBinding = await _context.Weights
                    .AnyAsync(w => w.Cabinet!.CabinetGroupId == weight.Cabinet.CabinetGroupId
                        && w.SubCode == normalizedOldSubCode && w.Id != weightId);
                if (!stillHasBinding)
                    await _monitoringPoolService.DeactivateMonitoringItemAsync(weight.Cabinet.CabinetGroupId, normalizedOldSubCode);
            }
        }

        // 接入设备控制服务，下发绑定/解绑信息到设备
        try
        {
            if (isUnbind)
            {
                // 解绑时下发清空信息
                var clearResult = await _deviceControlService.SendWeightClearAsync(weight);
                if (!clearResult.IsSuccess)
                {
                    _logger.LogWarning("货位 {WeightName} 解绑信息下发失败: {Error}，数据库已更新",
                        weight.Name, clearResult.ErrorMessage);
                }
            }
            else
            {
                // 绑定/重绑时下发商品信息
                var goods = await _context.Goods.FirstOrDefaultAsync(g => g.SubCode == normalizedNewSubCode);
                if (goods != null)
                {
                    var bindResult = await _deviceControlService.SendWeightBindingAsync(weight, goods);
                    if (!bindResult.IsSuccess)
                    {
                        _logger.LogWarning("货位 {WeightName} 绑定信息下发失败: {Error}，数据库已更新",
                            weight.Name, bindResult.ErrorMessage);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            // 设备控制失败不阻断主流程，仅记录日志
            _logger.LogError(ex, "货位 {WeightName} 设备控制异常", weight.Name);
        }

        return Result.Success();
    }

    private Task RefreshOwnershipCacheAsync()
    {
        return _ownershipCache.RefreshAsync();
    }
}
