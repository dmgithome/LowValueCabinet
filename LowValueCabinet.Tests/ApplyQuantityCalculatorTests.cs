using LowValueCabinet.Domain.Entities.Monitoring;
using LowValueCabinet.Infrastructure.Services;

namespace LowValueCabinet.Tests;

public class ApplyQuantityCalculatorTests
{
    [Fact]
    public void Calculate_FixedMode_ReturnsRoundedQuantity()
    {
        var strategy = new MonitoringStrategy
        {
            QuantityMode = 0,
            FixedApplyQuantity = 7
        };

        var result = ApplyQuantityCalculator.Calculate(strategy, currentTotal: 3, sellPkgUnitNum: 5);

        Assert.True(result.IsConfigured);
        Assert.Equal(7, result.RawQuantity);
        Assert.Equal(10, result.RoundedQuantity);
    }

    [Fact]
    public void Calculate_TargetMode_ReturnsTargetMinusCurrentAndRounded()
    {
        var strategy = new MonitoringStrategy
        {
            QuantityMode = 1,
            TargetStockQuantity = 26
        };

        var result = ApplyQuantityCalculator.Calculate(strategy, currentTotal: 7, sellPkgUnitNum: 10);

        Assert.True(result.IsConfigured);
        Assert.Equal(19, result.RawQuantity);
        Assert.Equal(20, result.RoundedQuantity);
    }

    [Fact]
    public void Calculate_TargetMode_WhenNoNeed_ReturnsZeroQuantity()
    {
        var strategy = new MonitoringStrategy
        {
            QuantityMode = 1,
            TargetStockQuantity = 10
        };

        var result = ApplyQuantityCalculator.Calculate(strategy, currentTotal: 12, sellPkgUnitNum: 6);

        Assert.True(result.IsConfigured);
        Assert.Equal(-2, result.RawQuantity);
        Assert.Equal(0, result.RoundedQuantity);
    }

    [Fact]
    public void Calculate_FixedModeWithoutValue_ReturnsNotConfigured()
    {
        var strategy = new MonitoringStrategy
        {
            QuantityMode = 0,
            FixedApplyQuantity = 0
        };

        var result = ApplyQuantityCalculator.Calculate(strategy, currentTotal: 0, sellPkgUnitNum: null);

        Assert.False(result.IsConfigured);
        Assert.Equal(0, result.RoundedQuantity);
    }
}
