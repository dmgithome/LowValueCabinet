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

    /// <summary>
    /// 用于 SPD 绑定的本机 IP（来自 MQTT 设置 LocalHostIp；若未配置则会回退为 127.0.0.1）。
    /// </summary>
    public string SpdBindLocalIp { get; set; } = "127.0.0.1";

    /// <summary>
    /// 是否已显式配置本机 IP（LocalHostIp）。
    /// </summary>
    public bool IsSpdBindLocalIpConfigured { get; set; }
}
