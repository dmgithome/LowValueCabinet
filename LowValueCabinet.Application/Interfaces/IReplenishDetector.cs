using LowValueCabinet.Domain.Common;

namespace LowValueCabinet.Application.Interfaces;

/// <summary>
/// 补货检测服务接口
/// 实现防抖机制，延迟检测补货是否完成
/// </summary>
public interface IReplenishDetector
{
    /// <summary>
    /// 调度补货检测
    /// 将 (cabinetGroupId, subCode) 放入检测队列
    /// 若已存在则刷新时间，若不存在则新建延迟任务
    /// </summary>
    void ScheduleReplenishCheck(int cabinetGroupId, string subCode);

    /// <summary>
    /// 取消补货检测
    /// </summary>
    void CancelReplenishCheck(int cabinetGroupId, string subCode);

    /// <summary>
    /// 获取待检测的数量
    /// </summary>
    int GetPendingCount();

    /// <summary>
    /// 清除所有待检测项
    /// </summary>
    void ClearAll();
}
