using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Monitoring;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Web.Controllers;
using LowValueCabinet.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LowValueCabinet.Tests;

public class MonitoringRealtimeActionsTests
{
    [Fact]
    public async Task UpdateAutoApplyRealtime_ValidWeekAndTimeRequest_ReturnsOkAndPersists()
    {
        using var context = CreateDbContext(out var connection);
        using var _ = connection;
        var controller = new MonitoringController(new FakeMonitoringPoolService(), null!, null!, context);

        var request = new UpdateAutoApplySettingsRequest
        {
            GlobalWarningEnabled = true,
            Enabled = true,
            TriggerMode = 1,
            ExecuteTimePoints = "09:00,18:00",
            ExecuteWeekDays = "1,3,5",
            BlockRetriggerUntilReplenished = true
        };

        var actionResult = await controller.UpdateAutoApplyRealtime(request);

        var ok = Assert.IsType<OkObjectResult>(actionResult);
        var response = Assert.IsType<RealtimeSaveResponse>(ok.Value);
        Assert.True(response.Success);

        var saved = await context.SetAutoApplications.SingleAsync();
        Assert.True(saved.GlobalWarningEnabled);
        Assert.True(saved.Enabled);
        Assert.Equal(1, saved.TriggerMode);
        Assert.Equal("09:00,18:00", saved.ExecuteTimePoints);
        Assert.Equal("1,3,5", saved.ExecuteWeekDays);
        Assert.True(saved.BlockRetriggerUntilReplenished);
    }

    [Fact]
    public async Task UpdateAutoApplyRealtime_InvalidTimePoints_ReturnsBadRequest()
    {
        using var context = CreateDbContext(out var connection);
        using var _ = connection;
        var controller = new MonitoringController(new FakeMonitoringPoolService(), null!, null!, context);

        var request = new UpdateAutoApplySettingsRequest
        {
            GlobalWarningEnabled = true,
            Enabled = true,
            TriggerMode = 1,
            ExecuteWeekDays = "1,3,5",
            ExecuteTimePoints = "25:10"
        };

        var actionResult = await controller.UpdateAutoApplyRealtime(request);

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult);
        var response = Assert.IsType<RealtimeSaveResponse>(badRequest.Value);
        Assert.False(response.Success);
        Assert.True(response.FieldErrors.ContainsKey("ExecuteTimePoints"));
    }

    [Fact]
    public async Task UpdateStrategyRealtime_ValidRequest_ReturnsOkAndCallsService()
    {
        using var context = CreateDbContext(out var connection);
        using var _ = connection;

        context.MonitoringStrategies.Add(new MonitoringStrategy
        {
            CabinetGroupId = 1,
            SubCode = "00001-0001",
            IsWarningEnabled = true,
            IsAutoApplyEnabled = true,
            WarningLine = 10,
            SevereShortageLine = 5,
            QuantityMode = 0,
            FixedApplyQuantity = 5,
            TargetStockQuantity = 20,
            CreatedAt = DateTime.Now.AddMinutes(-10),
            UpdatedAt = DateTime.Now.AddMinutes(-10)
        });
        await context.SaveChangesAsync();

        var fakePool = new FakeMonitoringPoolService();
        var controller = new MonitoringController(fakePool, null!, null!, context);

        var request = new UpdateStrategyRealtimeRequest
        {
            CabinetGroupId = 1,
            SubCode = "00001-0001",
            Request = new UpdateMonitoringStrategyRequest
            {
                IsWarningEnabled = true,
                IsAutoApplyEnabled = false,
                WarningLine = 12,
                SevereShortageLine = 6,
                QuantityMode = 1,
                FixedApplyQuantity = 0,
                TargetStockQuantity = 18
            }
        };

        var actionResult = await controller.UpdateStrategyRealtime(request);

        var ok = Assert.IsType<OkObjectResult>(actionResult);
        var response = Assert.IsType<RealtimeSaveResponse>(ok.Value);
        Assert.True(response.Success);
        Assert.NotNull(response.UpdatedAt);

        Assert.NotNull(fakePool.LastUpdateRequest);
        Assert.Equal(1, fakePool.LastCabinetGroupId);
        Assert.Equal("00001-0001", fakePool.LastSubCode);
        Assert.Equal(12, fakePool.LastUpdateRequest!.WarningLine);
        Assert.Equal(1, fakePool.LastUpdateRequest.QuantityMode);
    }

    [Fact]
    public async Task UpdateStrategyRealtime_WhenServiceFails_ReturnsFieldError()
    {
        using var context = CreateDbContext(out var connection);
        using var _ = connection;

        context.MonitoringStrategies.Add(new MonitoringStrategy
        {
            CabinetGroupId = 2,
            SubCode = "00002-0001",
            IsWarningEnabled = true,
            IsAutoApplyEnabled = true,
            WarningLine = 10,
            SevereShortageLine = 5,
            QuantityMode = 0,
            FixedApplyQuantity = 5,
            TargetStockQuantity = 0
        });
        await context.SaveChangesAsync();

        var fakePool = new FakeMonitoringPoolService
        {
            NextUpdateResult = Result.Failure("预警线不能小于 0")
        };
        var controller = new MonitoringController(fakePool, null!, null!, context);

        var actionResult = await controller.UpdateStrategyRealtime(new UpdateStrategyRealtimeRequest
        {
            CabinetGroupId = 2,
            SubCode = "00002-0001",
            Request = new UpdateMonitoringStrategyRequest
            {
                IsWarningEnabled = true,
                IsAutoApplyEnabled = true,
                WarningLine = -1,
                SevereShortageLine = 0,
                QuantityMode = 0,
                FixedApplyQuantity = 1,
                TargetStockQuantity = 0
            }
        });

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult);
        var response = Assert.IsType<RealtimeSaveResponse>(badRequest.Value);
        Assert.False(response.Success);
        Assert.True(response.FieldErrors.ContainsKey("WarningLine"));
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

    private sealed class FakeMonitoringPoolService : IMonitoringPoolService
    {
        public Result NextUpdateResult { get; set; } = Result.Success();
        public int LastCabinetGroupId { get; private set; }
        public string LastSubCode { get; private set; } = string.Empty;
        public UpdateMonitoringStrategyRequest? LastUpdateRequest { get; private set; }

        public Task<Result<MonitoringItem>> EnsureMonitoringItemAsync(int cabinetGroupId, string subCode)
        {
            return Task.FromResult(Result.Success(new MonitoringItem
            {
                CabinetGroupId = cabinetGroupId,
                SubCode = subCode
            }));
        }

        public Task<Result> DeactivateMonitoringItemAsync(int cabinetGroupId, string subCode)
        {
            return Task.FromResult(Result.Success());
        }

        public Task<Result> UpdateCurrentTotalAsync(int cabinetGroupId, string subCode, int currentTotal)
        {
            return Task.FromResult(Result.Success());
        }

        public Task<MonitoringItem?> GetMonitoringItemAsync(int cabinetGroupId, string subCode)
        {
            return Task.FromResult<MonitoringItem?>(null);
        }

        public Task<IEnumerable<MonitoringItem>> GetActiveMonitoringItemsAsync()
        {
            return Task.FromResult<IEnumerable<MonitoringItem>>(Array.Empty<MonitoringItem>());
        }

        public Task<IEnumerable<MonitoringItem>> GetMonitoringItemsByCabinetGroupAsync(int cabinetGroupId)
        {
            return Task.FromResult<IEnumerable<MonitoringItem>>(Array.Empty<MonitoringItem>());
        }

        public Task<MonitoringStrategy?> GetStrategyAsync(int cabinetGroupId, string subCode)
        {
            return Task.FromResult<MonitoringStrategy?>(null);
        }

        public Task<Result> UpdateStrategyAsync(int cabinetGroupId, string subCode, UpdateMonitoringStrategyRequest request)
        {
            LastCabinetGroupId = cabinetGroupId;
            LastSubCode = subCode;
            LastUpdateRequest = request;
            return Task.FromResult(NextUpdateResult);
        }
    }
}
