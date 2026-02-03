using LowValueCabinet.Domain.Common;

namespace LowValueCabinet.Application.Interfaces;

/// <summary>
/// 中心库数据上报服务接口
/// 定期向中心库上报货柜状态和库存信息
/// </summary>
public interface IReportDataService
{
    /// <summary>
    /// 执行一次数据上报
    /// </summary>
    Task<Result> ReportDataOnceAsync();

    /// <summary>
    /// 获取待上报的数据
    /// </summary>
    Task<IEnumerable<CabinetReportData>> GetReportDataAsync();
}

/// <summary>
/// 货柜上报数据
/// </summary>
public class CabinetReportData
{
    /// <summary>
    /// 科室名称
    /// </summary>
    public string? DepName { get; set; }

    /// <summary>
    /// 科室 MAC
    /// </summary>
    public string? DepMac { get; set; }

    /// <summary>
    /// 科室位置
    /// </summary>
    public string? DepLocation { get; set; }

    /// <summary>
    /// 设备名称
    /// </summary>
    public string? DeviceName { get; set; }

    /// <summary>
    /// 设备类型（2=货柜）
    /// </summary>
    public int DeviceType { get; set; } = 2;

    /// <summary>
    /// 设备 IP
    /// </summary>
    public string? DeviceIP { get; set; }

    /// <summary>
    /// 设备状态（1=正常，0=异常）
    /// </summary>
    public int DeviceState { get; set; }

    /// <summary>
    /// 规格数量（商品种类数）
    /// </summary>
    public int SpecificationsCount { get; set; }

    /// <summary>
    /// 商品总数量
    /// </summary>
    public int GoodsCount { get; set; }
}
