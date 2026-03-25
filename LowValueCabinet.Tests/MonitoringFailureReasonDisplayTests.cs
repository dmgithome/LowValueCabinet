using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Monitoring;
using LowValueCabinet.Domain.Enums;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Web.Controllers;
using LowValueCabinet.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LowValueCabinet.Tests;

public class MonitoringFailureReasonDisplayTests
{
    [Fact]
    public async Task Index_WhenMonitoringItemApplyFailed_PopulatesLatestFailureReason()
    {
        using var context = CreateDbContext(out var connection);
        using var _ = connection;

        var monitoringItemId = Guid.NewGuid();
        var monitoringItem = new MonitoringItem
        {
            Id = monitoringItemId,
            CabinetGroupId = 1,
            SubCode = "D00159",
            CurrentTotal = 1,
            LifecycleState = LifecycleState.ApplyFailed,
            Severity = Severity.Warning,
            IsInPool = true,
            LastStateChangedAt = DateTime.Now
        };

        context.MonitoringItems.Add(monitoringItem);
        context.MonitoringStateLogs.Add(new MonitoringStateLog
        {
            MonitoringItemId = monitoringItemId,
            OldState = LifecycleState.WarningPendingApply,
            NewState = LifecycleState.ApplyFailed,
            Severity = Severity.Warning,
            Reason = "自动申领失败: 申领商品缺少 SpsId 或不存在: D00159",
            ExtraData = "{\"failureReason\":\"申领商品缺少 SpsId 或不存在: D00159\"}",
            OccurredAt = DateTime.Now
        });
        await context.SaveChangesAsync();

        var controller = new MonitoringController(
            new FakeMonitoringPoolService(monitoringItem),
            new FakeMonitoringStateMachineService(),
            null!,
            context);

        var actionResult = await controller.Index(null, null, null, null, "overview");

        var view = Assert.IsType<ViewResult>(actionResult);
        var model = Assert.IsType<MonitoringViewModel>(view.Model);
        Assert.Equal("申领商品缺少 SpsId 或不存在: D00159", model.GetLatestFailureReason(monitoringItemId));
    }

    [Fact]
    public async Task Details_WhenMonitoringItemApplyFailed_ExposesLatestFailureReasonToView()
    {
        using var context = CreateDbContext(out var connection);
        using var _ = connection;

        var monitoringItemId = Guid.NewGuid();
        var monitoringItem = new MonitoringItem
        {
            Id = monitoringItemId,
            CabinetGroupId = 2,
            SubCode = "00002-0001",
            CurrentTotal = 0,
            LifecycleState = LifecycleState.ApplyFailed,
            Severity = Severity.SevereShortage,
            IsInPool = true,
            LastStateChangedAt = DateTime.Now
        };

        var logs = new[]
        {
            new MonitoringStateLog
            {
                MonitoringItemId = monitoringItemId,
                OldState = LifecycleState.WarningPendingApply,
                NewState = LifecycleState.ApplyFailed,
                Severity = Severity.SevereShortage,
                Reason = "自动申领失败: 货架组未绑定 SPD 仓库",
                ExtraData = "{\"failureReason\":\"货架组未绑定 SPD 仓库\"}",
                OccurredAt = DateTime.Now
            }
        };

        var controller = new MonitoringController(
            new FakeMonitoringPoolService(monitoringItem),
            new FakeMonitoringStateMachineService(logs),
            null!,
            context);

        var actionResult = await controller.Details(2, "00002-0001");

        var view = Assert.IsType<ViewResult>(actionResult);
        Assert.Equal("货架组未绑定 SPD 仓库", view.ViewData["LatestFailureReason"]);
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
        private readonly MonitoringItem _monitoringItem;

        public FakeMonitoringPoolService(MonitoringItem monitoringItem)
        {
            _monitoringItem = monitoringItem;
        }

        public Task<Result<MonitoringItem>> EnsureMonitoringItemAsync(int cabinetGroupId, string subCode)
        {
            return Task.FromResult(Result.Success(_monitoringItem));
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
            return Task.FromResult<MonitoringItem?>(_monitoringItem.CabinetGroupId == cabinetGroupId
                && _monitoringItem.SubCode == subCode
                ? _monitoringItem
                : null);
        }

        public Task<IEnumerable<MonitoringItem>> GetActiveMonitoringItemsAsync()
        {
            return Task.FromResult<IEnumerable<MonitoringItem>>(new[] { _monitoringItem });
        }

        public Task<IEnumerable<MonitoringItem>> GetMonitoringItemsByCabinetGroupAsync(int cabinetGroupId)
        {
            return Task.FromResult<IEnumerable<MonitoringItem>>(
                _monitoringItem.CabinetGroupId == cabinetGroupId
                    ? new[] { _monitoringItem }
                    : Array.Empty<MonitoringItem>());
        }

        public Task<MonitoringStrategy?> GetStrategyAsync(int cabinetGroupId, string subCode)
        {
            return Task.FromResult<MonitoringStrategy?>(null);
        }

        public Task<Result> UpdateStrategyAsync(int cabinetGroupId, string subCode, UpdateMonitoringStrategyRequest request)
        {
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class FakeMonitoringStateMachineService : IMonitoringStateMachineService
    {
        private readonly IEnumerable<MonitoringStateLog> _logs;

        public FakeMonitoringStateMachineService(IEnumerable<MonitoringStateLog>? logs = null)
        {
            _logs = logs ?? Array.Empty<MonitoringStateLog>();
        }

        public Task<Result> OnInventoryChangedAsync(int cabinetGroupId, string subCode, int currentTotal)
        {
            return Task.FromResult(Result.Success());
        }

        public Task<Result> OnApplyRequestedAsync(
            int cabinetGroupId,
            string subCode,
            bool success,
            bool isAuto,
            string? spdOrderNo = null,
            string? failureReason = null)
        {
            return Task.FromResult(Result.Success());
        }

        public Task<Result> OnReplenishDetectedAsync(int cabinetGroupId, string subCode, int replenishQuantity)
        {
            return Task.FromResult(Result.Success());
        }

        public Task<Result> OnCycleClosedAsync(int cabinetGroupId, string subCode, bool isManual = false)
        {
            return Task.FromResult(Result.Success());
        }

        public Task<Result> OnRetryApplyAsync(int cabinetGroupId, string subCode)
        {
            return Task.FromResult(Result.Success());
        }

        public Task<IEnumerable<MonitoringStateLog>> GetStateLogsAsync(Guid monitoringItemId, int? limit = null)
        {
            return Task.FromResult(_logs);
        }

        public Severity CalculateSeverity(int currentTotal, int warningLine, int severeShortageLine)
        {
            return Severity.Normal;
        }
    }
}
