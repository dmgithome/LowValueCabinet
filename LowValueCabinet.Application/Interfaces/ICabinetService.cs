using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Inventory;

namespace LowValueCabinet.Application.Interfaces;

/// <summary>
/// 货柜管理服务接口
/// </summary>
public interface ICabinetService
{
    // ========================================
    // 货架组管理
    // ========================================

    Task<PagedResult<CabinetGroup>> GetCabinetGroupsAsync(int pageIndex = 1, int pageSize = 20);
    Task<CabinetGroup?> GetCabinetGroupByIdAsync(int id);
    Task<Result<CabinetGroup>> CreateCabinetGroupAsync(CabinetGroup group);
    Task<Result> UpdateCabinetGroupAsync(CabinetGroup group);
    Task<Result> DeleteCabinetGroupAsync(int id);

    // ========================================
    // 货柜管理
    // ========================================

    Task<PagedResult<Cabinet>> GetCabinetsAsync(int? cabinetGroupId = null, int pageIndex = 1, int pageSize = 20);
    Task<Cabinet?> GetCabinetByIdAsync(int id);
    Task<Result<Cabinet>> CreateCabinetAsync(Cabinet cabinet);
    Task<Result> UpdateCabinetAsync(Cabinet cabinet);
    Task<Result> DeleteCabinetAsync(int id);

    // ========================================
    // 货位管理
    // ========================================

    Task<PagedResult<Weight>> GetWeightsAsync(int? cabinetId = null, string? subCode = null, int pageIndex = 1, int pageSize = 20);
    Task<Weight?> GetWeightByIdAsync(int id);
    Task<Result<Weight>> CreateWeightAsync(Weight weight);
    Task<Result> UpdateWeightAsync(Weight weight);
    Task<Result> DeleteWeightAsync(int id);

    /// <summary>
    /// 编辑货位绑定（绑定/重绑/解绑耗材）
    /// </summary>
    Task<Result> EditWeightBindingAsync(int weightId, string? newSubCode);
}
