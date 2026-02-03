using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Inventory;

namespace LowValueCabinet.Application.Interfaces;

/// <summary>
/// 库存服务接口
/// </summary>
public interface IInventoryService
{
    /// <summary>
    /// 添加库存变化记录
    /// </summary>
    Task<Result<RecordWeightGoodsNum>> AddHistoryRecordAsync(RecordWeightGoodsNum record);

    /// <summary>
    /// 根据传感器 ID 获取货位
    /// </summary>
    Task<Weight?> GetWeightBySensorAsync(string sensorId);

    /// <summary>
    /// 获取货架组下某商品的总库存
    /// </summary>
    Task<int> GetTotalByCabinetGroupAndSubCodeAsync(int cabinetGroupId, string subCode);

    /// <summary>
    /// 获取货架结构（货架组 -> 货柜 -> 货位）
    /// </summary>
    Task<IEnumerable<CabinetGroup>> GetStructureAsync();
}
