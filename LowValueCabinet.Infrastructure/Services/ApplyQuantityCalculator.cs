using LowValueCabinet.Domain.Entities.Monitoring;

namespace LowValueCabinet.Infrastructure.Services;

/// <summary>
/// 统一申领数量计算器（自动/手动共用）
/// </summary>
public static class ApplyQuantityCalculator
{
    public static ApplyQuantityCalculation Calculate(
        MonitoringStrategy strategy,
        int currentTotal,
        int? sellPkgUnitNum)
    {
        if (strategy.QuantityMode is < 0 or > 1)
        {
            return ApplyQuantityCalculation.Fail("补货模式无效");
        }

        if (strategy.QuantityMode == 0)
        {
            if (strategy.FixedApplyQuantity <= 0)
            {
                return ApplyQuantityCalculation.Fail("固定申领数量未配置");
            }

            var rounded = RoundUpToPackageMultiple(strategy.FixedApplyQuantity, sellPkgUnitNum);
            return ApplyQuantityCalculation.Success(strategy.FixedApplyQuantity, rounded);
        }

        if (strategy.TargetStockQuantity <= 0)
        {
            return ApplyQuantityCalculation.Fail("目标库存未配置");
        }

        var raw = strategy.TargetStockQuantity - currentTotal;
        if (raw <= 0)
        {
            return ApplyQuantityCalculation.Success(raw, 0);
        }

        var roundedQuantity = RoundUpToPackageMultiple(raw, sellPkgUnitNum);
        return ApplyQuantityCalculation.Success(raw, roundedQuantity);
    }

    public static int RoundUpToPackageMultiple(int quantity, int? sellPkgUnitNum)
    {
        if (!sellPkgUnitNum.HasValue || sellPkgUnitNum.Value <= 1)
        {
            return quantity;
        }

        var pkg = sellPkgUnitNum.Value;
        return (int)Math.Ceiling((double)quantity / pkg) * pkg;
    }
}

public readonly record struct ApplyQuantityCalculation(
    bool IsConfigured,
    int RawQuantity,
    int RoundedQuantity,
    string? ErrorMessage)
{
    public static ApplyQuantityCalculation Success(int rawQuantity, int roundedQuantity)
    {
        return new ApplyQuantityCalculation(true, rawQuantity, roundedQuantity, null);
    }

    public static ApplyQuantityCalculation Fail(string message)
    {
        return new ApplyQuantityCalculation(false, 0, 0, message);
    }
}
