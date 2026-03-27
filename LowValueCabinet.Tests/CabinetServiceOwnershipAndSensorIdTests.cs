using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Inventory;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace LowValueCabinet.Tests;

public class CabinetServiceOwnershipAndSensorIdTests
{
    [Fact]
    public async Task CreateWeightAsync_WhenSensorIdAlreadyExists_ReturnsFailure()
    {
        using var context = CreateDbContext(out var connection);
        using var _ = connection;
        var ownershipCache = new RecordingLocalOwnershipCache();
        var service = CreateService(context, ownershipCache);
        var cabinet = await SeedCabinetAsync(context, "11:22:33:44:55:66");

        context.Weights.Add(new Weight
        {
            CabinetId = cabinet.Id,
            Name = "现有货位",
            SensorId = "AA:BB:CC:DD:EE:FF",
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        });
        await context.SaveChangesAsync();

        var result = await service.CreateWeightAsync(new Weight
        {
            CabinetId = cabinet.Id,
            Name = "重复货位",
            SensorId = "aa:bb:cc:dd:ee:ff"
        });

        Assert.False(result.IsSuccess);
        Assert.Equal("传感器ID已存在，传感器ID具有唯一性，请检查后再试", result.ErrorMessage);
        Assert.Equal(0, ownershipCache.RefreshCount);
    }

    [Fact]
    public async Task UpdateWeightAsync_WhenSensorIdAlreadyExists_ReturnsFailure()
    {
        using var context = CreateDbContext(out var connection);
        using var _ = connection;
        var ownershipCache = new RecordingLocalOwnershipCache();
        var service = CreateService(context, ownershipCache);
        var cabinet = await SeedCabinetAsync(context, "11:22:33:44:55:66");

        var first = new Weight
        {
            CabinetId = cabinet.Id,
            Name = "货位一",
            SensorId = "AA:BB:CC:DD:EE:FF",
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };
        var second = new Weight
        {
            CabinetId = cabinet.Id,
            Name = "货位二",
            SensorId = "11:22:33:44:55:66",
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };

        context.Weights.AddRange(first, second);
        await context.SaveChangesAsync();

        second.SensorId = "aa:bb:cc:dd:ee:ff";
        var result = await service.UpdateWeightAsync(second);

        Assert.False(result.IsSuccess);
        Assert.Equal("传感器ID已存在，传感器ID具有唯一性，请检查后再试", result.ErrorMessage);
        Assert.Equal(0, ownershipCache.RefreshCount);
    }

    [Fact]
    public async Task CabinetAndWeightChanges_RefreshOwnershipCacheAfterEachSuccessfulSave()
    {
        using var context = CreateDbContext(out var connection);
        using var _ = connection;
        var ownershipCache = new RecordingLocalOwnershipCache();
        var service = CreateService(context, ownershipCache);
        var group = await SeedCabinetGroupAsync(context);

        var createCabinetResult = await service.CreateCabinetAsync(new Cabinet
        {
            CabinetGroupId = group.Id,
            Name = "货柜A",
            SdCode = "11:22:33:44:55:66"
        });

        Assert.True(createCabinetResult.IsSuccess);
        var cabinet = createCabinetResult.Data!;
        Assert.Equal(1, ownershipCache.RefreshCount);

        cabinet.Name = "货柜A-改";
        var updateCabinetResult = await service.UpdateCabinetAsync(cabinet);
        Assert.True(updateCabinetResult.IsSuccess);
        Assert.Equal(2, ownershipCache.RefreshCount);

        var createWeightResult = await service.CreateWeightAsync(new Weight
        {
            CabinetId = cabinet.Id,
            Name = "货位A1",
            SensorId = "AA:BB:CC:DD:EE:FF"
        });
        Assert.True(createWeightResult.IsSuccess);
        Assert.Equal(3, ownershipCache.RefreshCount);

        var weight = createWeightResult.Data!;
        weight.Name = "货位A1-改";
        var updateWeightResult = await service.UpdateWeightAsync(weight);
        Assert.True(updateWeightResult.IsSuccess);
        Assert.Equal(4, ownershipCache.RefreshCount);

        var deleteWeightResult = await service.DeleteWeightAsync(weight.Id);
        Assert.True(deleteWeightResult.IsSuccess);
        Assert.Equal(5, ownershipCache.RefreshCount);

        var deleteCabinetResult = await service.DeleteCabinetAsync(cabinet.Id);
        Assert.True(deleteCabinetResult.IsSuccess);
        Assert.Equal(6, ownershipCache.RefreshCount);
    }

    private static CabinetService CreateService(AppDbContext context, RecordingLocalOwnershipCache ownershipCache)
    {
        return new CabinetService(
            context,
            NullLogger<CabinetService>.Instance,
            new FakeMonitoringPoolService(),
            new FakeDeviceControlService(),
            new FakeSpdService(),
            ownershipCache);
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

    private static async Task<CabinetGroup> SeedCabinetGroupAsync(AppDbContext context)
    {
        var group = new CabinetGroup
        {
            Name = "测试货架组",
            IsActive = true,
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };

        context.CabinetGroups.Add(group);
        await context.SaveChangesAsync();
        return group;
    }

    private static async Task<Cabinet> SeedCabinetAsync(AppDbContext context, string sdCode)
    {
        var group = await SeedCabinetGroupAsync(context);
        var cabinet = new Cabinet
        {
            CabinetGroupId = group.Id,
            Name = "测试货柜",
            SdCode = sdCode,
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };

        context.Cabinets.Add(cabinet);
        await context.SaveChangesAsync();
        return cabinet;
    }

    private sealed class RecordingLocalOwnershipCache : ILocalOwnershipCache
    {
        public int RefreshCount { get; private set; }

        public bool IsSensorLocal(string sensorId) => true;
        public bool IsCabinetLocal(string cabinetMac) => true;

        public Task RefreshAsync(CancellationToken cancellationToken = default)
        {
            RefreshCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeSpdService : ISpdService
    {
        public Task<Result<List<RepositoryTree>>> GetRepositoriesFromSpdAsync() => Task.FromResult(Result.Failure<List<RepositoryTree>>("not used"));
        public Task<Result<SyncResult>> SyncRepositoriesAsync() => Task.FromResult(Result.Failure<SyncResult>("not used"));
        public Task<Result<List<Goods>>> GetAllGoodsFromSpdAsync() => Task.FromResult(Result.Failure<List<Goods>>("not used"));
        public Task<Result<List<Goods>>> GetGoodsIncrementalFromSpdAsync(DateTime startDate) => Task.FromResult(Result.Failure<List<Goods>>("not used"));
        public Task<Result<SyncResult>> SyncAllGoodsAsync() => Task.FromResult(Result.Failure<SyncResult>("not used"));
        public Task<Result<SyncResult>> SyncGoodsIncrementalAsync() => Task.FromResult(Result.Failure<SyncResult>("not used"));
        public Task<Result<string>> SubmitApplyOrderAsync(Domain.Entities.Apply.ApplyOrder order, IEnumerable<Domain.Entities.Apply.ApplyItem> items)
            => Task.FromResult(Result.Failure<string>("not used"));
        public Task<Domain.Entities.Integration.UpdateCursor?> GetCursorAsync(string name) => Task.FromResult<Domain.Entities.Integration.UpdateCursor?>(null);
        public Task<Result> UpdateCursorAsync(string name, DateTime cursorValue, string? result = null, int count = 0) => Task.FromResult(Result.Success());
        public Task<Result> BindRepositoryAsync(int rpId, string sdCode, string sdIp, int sdType, string rpName) => Task.FromResult(Result.Success());
        public Task<Result> UnbindRepositoryAsync(string sdCode) => Task.FromResult(Result.Success());
        public Task<Result> ForceUnbindRepositoryAsync(int rpId) => Task.FromResult(Result.Success());
    }

    private sealed class FakeMonitoringPoolService : IMonitoringPoolService
    {
        public Task<Result<LowValueCabinet.Domain.Entities.Monitoring.MonitoringItem>> EnsureMonitoringItemAsync(int cabinetGroupId, string subCode)
            => Task.FromResult(Result.Failure<LowValueCabinet.Domain.Entities.Monitoring.MonitoringItem>("not used"));
        public Task<Result> DeactivateMonitoringItemAsync(int cabinetGroupId, string subCode) => Task.FromResult(Result.Success());
        public Task<Result> UpdateCurrentTotalAsync(int cabinetGroupId, string subCode, int currentTotal) => Task.FromResult(Result.Success());
        public Task<LowValueCabinet.Domain.Entities.Monitoring.MonitoringItem?> GetMonitoringItemAsync(int cabinetGroupId, string subCode)
            => Task.FromResult<LowValueCabinet.Domain.Entities.Monitoring.MonitoringItem?>(null);
        public Task<IEnumerable<LowValueCabinet.Domain.Entities.Monitoring.MonitoringItem>> GetActiveMonitoringItemsAsync()
            => Task.FromResult<IEnumerable<LowValueCabinet.Domain.Entities.Monitoring.MonitoringItem>>(Array.Empty<LowValueCabinet.Domain.Entities.Monitoring.MonitoringItem>());
        public Task<IEnumerable<LowValueCabinet.Domain.Entities.Monitoring.MonitoringItem>> GetMonitoringItemsByCabinetGroupAsync(int cabinetGroupId)
            => Task.FromResult<IEnumerable<LowValueCabinet.Domain.Entities.Monitoring.MonitoringItem>>(Array.Empty<LowValueCabinet.Domain.Entities.Monitoring.MonitoringItem>());
        public Task<LowValueCabinet.Domain.Entities.Monitoring.MonitoringStrategy?> GetStrategyAsync(int cabinetGroupId, string subCode)
            => Task.FromResult<LowValueCabinet.Domain.Entities.Monitoring.MonitoringStrategy?>(null);
        public Task<Result> UpdateStrategyAsync(int cabinetGroupId, string subCode, UpdateMonitoringStrategyRequest request)
            => Task.FromResult(Result.Success());
    }

    private sealed class FakeDeviceControlService : IDeviceControlService
    {
        public Task<Result> BroadcastDiscoverCabinetsAsync() => Task.FromResult(Result.Success());
        public Task<Result> BroadcastDiscoverCabinetsCompatAsync() => Task.FromResult(Result.Success());
        public Task<List<DiscoveredDevice>> GetDiscoveredDevicesAsync() => Task.FromResult(new List<DiscoveredDevice>());
        public Task<Result> ClearDiscoveredDevicesAsync() => Task.FromResult(Result.Success());
        public Task<Result> RequestWeightListAsync(string cabinetMac) => Task.FromResult(Result.Success());
        public Task<List<DiscoveredWeight>> GetDiscoveredWeightsAsync(string cabinetMac) => Task.FromResult(new List<DiscoveredWeight>());
        public Task<Result> ClearDiscoveredWeightsAsync(string? cabinetMac = null) => Task.FromResult(Result.Success());
        public Task<Result> SendWeightBindingAsync(Weight weight, Goods goods) => Task.FromResult(Result.Success());
        public Task<Result> SendWeightClearAsync(Weight weight) => Task.FromResult(Result.Success());
        public Task<Result> SendAllWeightBindingsAsync(int cabinetId) => Task.FromResult(Result.Success());
        public Task<Result> SetCabinetScreenAsync(int cabinetId, int screenPage) => Task.FromResult(Result.Success());
        public Task<Result> SetWeightScreenAsync(int weightId, int screenPage) => Task.FromResult(Result.Success());
        public Task<Result> SetBackLightAsync(string cabinetMac, bool lightOn) => Task.FromResult(Result.Success());
        public Task<Result> SetAllBackLightAsync(bool lightOn) => Task.FromResult(Result.Success());
        public Task<Result> RebootCabinetAsync(string cabinetMac) => Task.FromResult(Result.Success());
        public Task<Result> RebootAllCabinetsAsync() => Task.FromResult(Result.Success());
        public Task<Result> RebootWeightAsync(string cabinetMac, string sensorId) => Task.FromResult(Result.Success());
    }
}
