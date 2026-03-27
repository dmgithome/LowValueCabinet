using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Inventory;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace LowValueCabinet.Tests;

public class CabinetGroupSpdBindingTests
{
    [Fact]
    public async Task CreateCabinetGroupAsync_WhenRpIdIsSet_BindsSpdFirst_AndOnFailureDoesNotPersist()
    {
        using var context = CreateDbContext();
        var spd = new FakeSpdService { BindResult = Result.Failure("spd bind failed") };

        var service = CreateService(context, spd);

        var group = new CabinetGroup
        {
            Name = "G1",
            RpId = 123,
            BindRepName = "仓库A"
        };

        var result = await service.CreateCabinetGroupAsync(group);

        Assert.False(result.IsSuccess);
        Assert.Empty(context.CabinetGroups);
        Assert.Single(spd.Calls);
        Assert.Equal("Bind(123,123)", spd.Calls[0]);
    }

    [Fact]
    public async Task UpdateCabinetGroupAsync_WhenRpIdChanges_UnbindsOld_AndIfBindNewFails_KeepsUnboundState()
    {
        using var context = CreateDbContext();
        var spd = new FakeSpdService
        {
            UnbindResult = Result.Success(),
            BindResult = Result.Failure("spd bind failed")
        };

        var service = CreateService(context, spd);

        var existing = new CabinetGroup
        {
            Name = "Old",
            RpId = 111,
            BindRepName = "OldRepo",
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };

        context.CabinetGroups.Add(existing);
        await context.SaveChangesAsync();

        var update = new CabinetGroup
        {
            Id = existing.Id,
            Name = "Old",
            RpId = 222,
            BindRepName = "NewRepo",
            Location = existing.Location,
            DepName = existing.DepName,
            DepLocation = existing.DepLocation,
            Code = existing.Code,
            IsActive = existing.IsActive
        };

        var result = await service.UpdateCabinetGroupAsync(update);
        Assert.False(result.IsSuccess);

        var saved = await context.CabinetGroups.AsNoTracking().FirstAsync(g => g.Id == existing.Id);
        Assert.Equal(0, saved.RpId);
        Assert.Null(saved.BindRepName);

        Assert.Equal(new[] { "Unbind(111)", "Bind(222,222)" }, spd.Calls);
    }

    [Fact]
    public async Task UpdateCabinetGroupAsync_WhenRpIdChanges_AndBindSucceeds_PersistsNewBinding()
    {
        using var context = CreateDbContext();
        var spd = new FakeSpdService
        {
            UnbindResult = Result.Success(),
            BindResult = Result.Success()
        };

        var service = CreateService(context, spd);

        var existing = new CabinetGroup
        {
            Name = "Old",
            RpId = 111,
            BindRepName = "OldRepo",
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };

        context.CabinetGroups.Add(existing);
        await context.SaveChangesAsync();

        var update = new CabinetGroup
        {
            Id = existing.Id,
            Name = "Old",
            RpId = 222,
            BindRepName = "NewRepo",
            Location = existing.Location,
            DepName = existing.DepName,
            DepLocation = existing.DepLocation,
            Code = existing.Code,
            IsActive = existing.IsActive
        };

        var result = await service.UpdateCabinetGroupAsync(update);
        Assert.True(result.IsSuccess);

        var saved = await context.CabinetGroups.AsNoTracking().FirstAsync(g => g.Id == existing.Id);
        Assert.Equal(222, saved.RpId);
        Assert.Equal("NewRepo", saved.BindRepName);

        Assert.Equal(new[] { "Unbind(111)", "Bind(222,222)" }, spd.Calls);
    }

    private static CabinetService CreateService(AppDbContext context, FakeSpdService spd)
    {
        return new CabinetService(
            context,
            NullLogger<CabinetService>.Instance,
            new FakeMonitoringPoolService(),
            new FakeDeviceControlService(),
            spd,
            new FakeLocalOwnershipCache());
    }

    private static AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;

        var context = new AppDbContext(options);
        context.Database.OpenConnection();
        context.Database.EnsureCreated();
        return context;
    }

    private sealed class FakeSpdService : ISpdService
    {
        public List<string> Calls { get; } = new();

        public Result BindResult { get; set; } = Result.Success();
        public Result UnbindResult { get; set; } = Result.Success();

        public Task<Result<List<RepositoryTree>>> GetRepositoriesFromSpdAsync() => Task.FromResult(Result.Failure<List<RepositoryTree>>("not used"));
        public Task<Result<SyncResult>> SyncRepositoriesAsync() => Task.FromResult(Result.Failure<SyncResult>("not used"));
        public Task<Result<List<Goods>>> GetAllGoodsFromSpdAsync() => Task.FromResult(Result.Failure<List<Goods>>("not used"));
        public Task<Result<List<Goods>>> GetGoodsIncrementalFromSpdAsync(DateTime startDate) => Task.FromResult(Result.Failure<List<Goods>>("not used"));
        public Task<Result<SyncResult>> SyncAllGoodsAsync() => Task.FromResult(Result.Failure<SyncResult>("not used"));
        public Task<Result<SyncResult>> SyncGoodsIncrementalAsync() => Task.FromResult(Result.Failure<SyncResult>("not used"));
        public Task<Result<string>> SubmitApplyOrderAsync(Domain.Entities.Apply.ApplyOrder order, IEnumerable<Domain.Entities.Apply.ApplyItem> items)
            => Task.FromResult(Result.Failure<string>("not used"));
        public Task<Domain.Entities.Integration.UpdateCursor?> GetCursorAsync(string name) => Task.FromResult<Domain.Entities.Integration.UpdateCursor?>(null);
        public Task<Result> UpdateCursorAsync(string name, DateTime cursorValue, string? result = null, int count = 0)
            => Task.FromResult(Result.Success());

        public Task<Result> BindRepositoryAsync(int rpId, string sdCode, string sdIp, int sdType, string rpName)
        {
            Calls.Add($"Bind({rpId},{sdCode})");
            return Task.FromResult(BindResult);
        }

        public Task<Result> UnbindRepositoryAsync(string sdCode)
        {
            Calls.Add($"Unbind({sdCode})");
            return Task.FromResult(UnbindResult);
        }

        public Task<Result> ForceUnbindRepositoryAsync(int rpId)
        {
            Calls.Add($"ForceUnbind({rpId})");
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class FakeMonitoringPoolService : IMonitoringPoolService
    {
        public Task<Result<LowValueCabinet.Domain.Entities.Monitoring.MonitoringItem>> EnsureMonitoringItemAsync(int cabinetGroupId, string subCode)
            => Task.FromResult(Result.Failure<LowValueCabinet.Domain.Entities.Monitoring.MonitoringItem>("not used"));

        public Task<Result> DeactivateMonitoringItemAsync(int cabinetGroupId, string subCode)
            => Task.FromResult(Result.Success());

        public Task<Result> UpdateCurrentTotalAsync(int cabinetGroupId, string subCode, int currentTotal)
            => Task.FromResult(Result.Success());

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

    private sealed class FakeLocalOwnershipCache : ILocalOwnershipCache
    {
        public bool IsSensorLocal(string sensorId) => true;
        public bool IsCabinetLocal(string cabinetMac) => true;
        public Task RefreshAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
