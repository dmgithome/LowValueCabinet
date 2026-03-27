using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Enums;
using LowValueCabinet.Domain.Entities.Monitoring;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace LowValueCabinet.Tests;

public class InventoryUpdateUseCaseTests
{
    [Fact]
    public async Task QuantityUnchanged_DoesNotWriteHistory_OrDriveMonitoring_OrScheduleReplenish()
    {
        using var context = CreateDbContext(out var connection);
        using var _ = connection;

        var (cabinetGroupId, subCode) = await SeedWeightAsync(
            context,
            sensorId: "AA:BB:CC:DD:EE:01",
            subCode: "A",
            total: 10,
            totalWeight: 1000);

        var fakePool = new FakeMonitoringPoolService();
        var fakeStateMachine = new FakeMonitoringStateMachineService();
        var fakeReplenishDetector = new FakeReplenishDetector();

        var useCase = new InventoryUpdateUseCase(
            context,
            NullLogger<InventoryUpdateUseCase>.Instance,
            fakePool,
            fakeStateMachine,
            fakeReplenishDetector);

        var result = await useCase.HandleSensorSnapshotAsync(new SensorValueChange
        {
            SensorId = "aa:bb:cc:dd:ee:01",
            Total = 10,
            TotalWeight = 1500
        });

        Assert.True(result.IsSuccess);
        Assert.Empty(context.RecordWeightGoodsNums);
        Assert.Empty(fakePool.UpdateCalls);
        Assert.Empty(fakeStateMachine.InventoryChangedCalls);
        Assert.Empty(fakeReplenishDetector.ScheduledChecks);

        var refreshed = await context.Weights.FirstAsync(w => w.SensorId == "AA:BB:CC:DD:EE:01");
        Assert.Equal(10, refreshed.Total);
        Assert.Equal(1000, refreshed.TotalWeight);
    }

    [Fact]
    public async Task QuantityChanged_UpdatesWeight_WritesHistory_AndUpdatesMonitoring()
    {
        using var context = CreateDbContext(out var connection);
        using var _ = connection;

        var (cabinetGroupId, subCode) = await SeedWeightAsync(
            context,
            sensorId: "AA:BB:CC:DD:EE:01",
            subCode: "A",
            total: 10,
            totalWeight: 1000);

        await SeedWeightAsync(
            context,
            cabinetGroupId: cabinetGroupId,
            sensorId: "AA:BB:CC:DD:EE:02",
            subCode: "A",
            total: 3,
            totalWeight: 300);

        var fakePool = new FakeMonitoringPoolService();
        var fakeStateMachine = new FakeMonitoringStateMachineService();
        var fakeReplenishDetector = new FakeReplenishDetector();

        var useCase = new InventoryUpdateUseCase(
            context,
            NullLogger<InventoryUpdateUseCase>.Instance,
            fakePool,
            fakeStateMachine,
            fakeReplenishDetector);

        var result = await useCase.HandleSensorSnapshotAsync(new SensorValueChange
        {
            SensorId = "aa:bb:cc:dd:ee:01",
            Total = 8,
            TotalWeight = 800
        });

        Assert.True(result.IsSuccess);

        var refreshed = await context.Weights.FirstAsync(w => w.SensorId == "AA:BB:CC:DD:EE:01");
        Assert.Equal(8, refreshed.Total);
        Assert.Equal(800, refreshed.TotalWeight);

        var history = Assert.Single(context.RecordWeightGoodsNums);
        Assert.Equal("AA:BB:CC:DD:EE:01", history.SensorId);
        Assert.Equal(8, history.CurrentNum);
        Assert.Equal(-2, history.ChangeNum);

        // 当前实现：监控池只负责 EnsureMonitoringItem（确保存在），库存变化由状态机驱动
        Assert.Empty(fakePool.UpdateCalls);

        var smCall = Assert.Single(fakeStateMachine.InventoryChangedCalls);
        Assert.Equal(cabinetGroupId, smCall.CabinetGroupId);
        Assert.Equal(subCode, smCall.SubCode);
        Assert.Equal(11, smCall.CurrentTotal);

        Assert.Empty(fakeReplenishDetector.ScheduledChecks);
    }

    [Fact]
    public async Task QuantityIncreased_SchedulesReplenishCheck()
    {
        using var context = CreateDbContext(out var connection);
        using var _ = connection;

        var (cabinetGroupId, subCode) = await SeedWeightAsync(
            context,
            sensorId: "AA:BB:CC:DD:EE:01",
            subCode: "A",
            total: 10,
            totalWeight: 1000);

        var fakePool = new FakeMonitoringPoolService();
        var fakeStateMachine = new FakeMonitoringStateMachineService();
        var fakeReplenishDetector = new FakeReplenishDetector();

        var useCase = new InventoryUpdateUseCase(
            context,
            NullLogger<InventoryUpdateUseCase>.Instance,
            fakePool,
            fakeStateMachine,
            fakeReplenishDetector);

        var result = await useCase.HandleSensorSnapshotAsync(new SensorValueChange
        {
            SensorId = "aa:bb:cc:dd:ee:01",
            Total = 12,
            TotalWeight = 1200
        });

        Assert.True(result.IsSuccess);

        var scheduled = Assert.Single(fakeReplenishDetector.ScheduledChecks);
        Assert.Equal(cabinetGroupId, scheduled.CabinetGroupId);
        Assert.Equal(subCode, scheduled.SubCode);
    }

    private static AppDbContext CreateDbContext(out SqliteConnection connection)
    {
        connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        var context = new AppDbContext(options);
        context.Database.EnsureCreated();
        return context;
    }

    private static async Task<(int CabinetGroupId, string SubCode)> SeedWeightAsync(
        AppDbContext context,
        string sensorId,
        string subCode,
        int total,
        decimal totalWeight,
        int? cabinetGroupId = null)
    {
        var groupId = cabinetGroupId ?? 0;
        if (groupId <= 0)
        {
            var group = new LowValueCabinet.Domain.Entities.Inventory.CabinetGroup
            {
                Name = "G1"
            };
            context.CabinetGroups.Add(group);

            var cabinet = new LowValueCabinet.Domain.Entities.Inventory.Cabinet
            {
                Name = "C1",
                CabinetGroup = group
            };
            context.Cabinets.Add(cabinet);

            var weight = new LowValueCabinet.Domain.Entities.Inventory.Weight
            {
                Name = "W1",
                SensorId = sensorId,
                SubCode = subCode,
                Total = total,
                TotalWeight = totalWeight,
                State = true,
                Cabinet = cabinet
            };
            context.Weights.Add(weight);

            await context.SaveChangesAsync();
            return (group.Id, subCode);
        }

        var existingCabinet = await context.Cabinets.FirstAsync(c => c.CabinetGroupId == groupId);
        context.Weights.Add(new LowValueCabinet.Domain.Entities.Inventory.Weight
        {
            Name = "W2",
            SensorId = sensorId,
            SubCode = subCode,
            Total = total,
            TotalWeight = totalWeight,
            State = true,
            CabinetId = existingCabinet.Id
        });

        await context.SaveChangesAsync();
        return (groupId, subCode);
    }

    private sealed record MonitoringUpdateCall(int CabinetGroupId, string SubCode, int CurrentTotal);

    private sealed class FakeMonitoringPoolService : IMonitoringPoolService
    {
        public List<MonitoringUpdateCall> UpdateCalls { get; } = new();

        public Task<Result<MonitoringItem>> EnsureMonitoringItemAsync(int cabinetGroupId, string subCode)
        {
            var item = new MonitoringItem
            {
                CabinetGroupId = cabinetGroupId,
                SubCode = subCode,
                IsInPool = true,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };

            return Task.FromResult(Result.Success(item));
        }

        public Task<Result> DeactivateMonitoringItemAsync(int cabinetGroupId, string subCode)
            => Task.FromResult(Result.Success());

        public Task<Result> UpdateCurrentTotalAsync(int cabinetGroupId, string subCode, int currentTotal)
        {
            UpdateCalls.Add(new MonitoringUpdateCall(cabinetGroupId, subCode, currentTotal));
            return Task.FromResult(Result.Success());
        }

        public Task<MonitoringItem?> GetMonitoringItemAsync(int cabinetGroupId, string subCode)
            => Task.FromResult<MonitoringItem?>(null);

        public Task<IEnumerable<MonitoringItem>> GetActiveMonitoringItemsAsync()
            => Task.FromResult<IEnumerable<MonitoringItem>>(Array.Empty<MonitoringItem>());

        public Task<IEnumerable<MonitoringItem>> GetMonitoringItemsByCabinetGroupAsync(int cabinetGroupId)
            => Task.FromResult<IEnumerable<MonitoringItem>>(Array.Empty<MonitoringItem>());

        public Task<MonitoringStrategy?> GetStrategyAsync(int cabinetGroupId, string subCode)
            => Task.FromResult<MonitoringStrategy?>(null);

        public Task<Result> UpdateStrategyAsync(int cabinetGroupId, string subCode, UpdateMonitoringStrategyRequest request)
            => Task.FromResult(Result.Success());
    }

    private sealed class FakeMonitoringStateMachineService : IMonitoringStateMachineService
    {
        public List<MonitoringUpdateCall> InventoryChangedCalls { get; } = new();

        public Task<Result> OnInventoryChangedAsync(int cabinetGroupId, string subCode, int currentTotal)
        {
            InventoryChangedCalls.Add(new MonitoringUpdateCall(cabinetGroupId, subCode, currentTotal));
            return Task.FromResult(Result.Success());
        }

        public Task<Result> OnApplyRequestedAsync(int cabinetGroupId, string subCode, bool success, bool isAuto, string? spdOrderNo = null,
            string? failureReason = null)
            => throw new NotImplementedException();

        public Task<Result> OnReplenishDetectedAsync(int cabinetGroupId, string subCode, int replenishQuantity)
            => throw new NotImplementedException();

        public Task<Result> OnCycleClosedAsync(int cabinetGroupId, string subCode, bool isManual = false)
            => throw new NotImplementedException();

        public Task<Result> OnRetryApplyAsync(int cabinetGroupId, string subCode)
            => throw new NotImplementedException();

        public Task<IEnumerable<MonitoringStateLog>> GetStateLogsAsync(Guid monitoringItemId, int? limit = null)
            => throw new NotImplementedException();

        public Severity CalculateSeverity(int currentTotal, int warningLine, int severeShortageLine)
            => throw new NotImplementedException();
    }

    private sealed record ScheduledCheck(int CabinetGroupId, string SubCode);

    private sealed class FakeReplenishDetector : IReplenishDetector
    {
        public List<ScheduledCheck> ScheduledChecks { get; } = new();

        public void ScheduleReplenishCheck(int cabinetGroupId, string subCode)
        {
            ScheduledChecks.Add(new ScheduledCheck(cabinetGroupId, subCode));
        }

        public void CancelReplenishCheck(int cabinetGroupId, string subCode)
        {
        }

        public int GetPendingCount() => ScheduledChecks.Count;

        public void ClearAll()
        {
            ScheduledChecks.Clear();
        }
    }
}
