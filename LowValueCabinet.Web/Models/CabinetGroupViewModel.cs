using LowValueCabinet.Domain.Entities.Inventory;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace LowValueCabinet.Web.Models;

/// <summary>
/// 货架组编辑视图模型
/// </summary>
public class CabinetGroupEditViewModel
{
    public CabinetGroup CabinetGroup { get; set; } = new();

    /// <summary>
    /// SPD 仓库下拉列表
    /// </summary>
    public List<SelectListItem> RepositoryList { get; set; } = new();
}
