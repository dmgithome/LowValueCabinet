using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Inventory;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace LowValueCabinet.Infrastructure.Services;

/// <summary>
/// 库存服务实现
/// </summary>
public class InventoryService : IInventoryService
{
    private readonly AppDbContext _context;

    public InventoryService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<Result<RecordWeightGoodsNum>> AddHistoryRecordAsync(RecordWeightGoodsNum record)
    {
        _context.RecordWeightGoodsNums.Add(record);
        await _context.SaveChangesAsync();
        return Result.Success(record);
    }

    public async Task<Weight?> GetWeightBySensorAsync(string sensorId)
    {
        return await _context.Weights
            .Include(w => w.Cabinet)
            .ThenInclude(c => c!.CabinetGroup)
            .FirstOrDefaultAsync(w => w.SensorId == sensorId);
    }

    public async Task<int> GetTotalByCabinetGroupAndSubCodeAsync(int cabinetGroupId, string subCode)
    {
        return await _context.Weights
            .Where(w => w.Cabinet != null
                && w.Cabinet.CabinetGroupId == cabinetGroupId
                && w.SubCode == subCode
                && w.State)
            .SumAsync(w => w.Total);
    }

    public async Task<IEnumerable<CabinetGroup>> GetStructureAsync()
    {
        return await _context.CabinetGroups
            .Include(g => g.Cabinets)
            .ThenInclude(c => c.Weights)
            .Where(g => g.IsActive)
            .OrderBy(g => g.Name)
            .ToListAsync();
    }
}
