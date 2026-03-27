using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Settings;
using LowValueCabinet.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace LowValueCabinet.Tests;

public class MqttInboundServiceTests
{
    [Fact]
    public async Task HandleMessageAsync_NormalizesSensorIdAndCabinetMacBeforeDispatch()
    {
        var goodsService = new RecordingGoodsNumChangedService();
        var connectStateService = new RecordingConnectStateService();

        await using var provider = new ServiceCollection()
            .AddSingleton<IConnectStateService>(connectStateService)
            .BuildServiceProvider();

        var service = new MqttInboundService(
            NullLogger<MqttInboundService>.Instance,
            provider.GetRequiredService<IServiceScopeFactory>(),
            goodsService,
            new FakeCentralMqttClient(),
            new FakeLocalOwnershipCache(),
            new DeviceActivityTracker());

        var payload = """
                      {
                        "sensorid": "aa:bb:cc:dd:ee:ff",
                        "cabinetMac": "11:22:33:44:55:66",
                        "total": 3,
                        "totalweight": 12.5
                      }
                      """;

        await service.HandleMessageAsync("sensorValue", payload);

        var change = Assert.Single(goodsService.Changes);
        Assert.Equal("AA:BB:CC:DD:EE:FF", change.SensorId);
        Assert.Equal("11:22:33:44:55:66", change.CabinetMac);
        Assert.Equal("AA:BB:CC:DD:EE:FF", connectStateService.LastSensorId);
        Assert.Equal("11:22:33:44:55:66", connectStateService.LastCabinetMac);
    }

    private sealed class RecordingGoodsNumChangedService : IGoodsNumChangedService
    {
        public List<SensorValueChange> Changes { get; } = new();

        public Task AddSensorValueAsync(SensorValueChange sensorValue)
        {
            Changes.Add(sensorValue);
            return Task.CompletedTask;
        }

        public int GetPendingCount() => 0;
        public void ClearAll()
        {
        }
    }

    private sealed class RecordingConnectStateService : IConnectStateService
    {
        public string? LastCabinetMac { get; private set; }
        public string? LastSensorId { get; private set; }

        public Task<Result<ConnectStateCheckResult>> RunCheckOnceAsync()
            => Task.FromResult(Result.Success(new ConnectStateCheckResult()));
        public Task<IEnumerable<CabinetConnectState>> GetCabinetStatesAsync()
            => Task.FromResult<IEnumerable<CabinetConnectState>>(Array.Empty<CabinetConnectState>());
        public Task<IEnumerable<WeightConnectState>> GetWeightStatesAsync()
            => Task.FromResult<IEnumerable<WeightConnectState>>(Array.Empty<WeightConnectState>());
        public Task<IEnumerable<CabinetConnectState>> GetAbnormalCabinetsAsync()
            => Task.FromResult<IEnumerable<CabinetConnectState>>(Array.Empty<CabinetConnectState>());
        public Task<IEnumerable<WeightConnectState>> GetAbnormalWeightsAsync()
            => Task.FromResult<IEnumerable<WeightConnectState>>(Array.Empty<WeightConnectState>());
        public Task<Result> UpdateCabinetStateAsync(int cabinetId, string state) => Task.FromResult(Result.Success());
        public Task<Result> UpdateWeightStateAsync(int weightId, string state) => Task.FromResult(Result.Success());

        public Task<Result> MarkCabinetOnlineByMacAsync(string cabinetMac)
        {
            LastCabinetMac = cabinetMac;
            return Task.FromResult(Result.Success());
        }

        public Task<Result> MarkWeightOnlineBySensorIdAsync(string sensorId)
        {
            LastSensorId = sensorId;
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class FakeCentralMqttClient : ICentralMqttClient
    {
        public bool IsConnected => false;
        public bool IsEnabled => false;
        public string? LastError => null;

        public Task ConnectAsync(MqttSettings settings, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task DisconnectAsync() => Task.CompletedTask;
        public Task RestartAsync(MqttSettings settings, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task PublishUpstreamAsync(string topic, string payload, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task PublishDownstreamAsync(string targetHostIp, string topic, string payload, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task PublishDownstreamRequestAsync(string targetCabinetMac, string topic, string payload, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeLocalOwnershipCache : ILocalOwnershipCache
    {
        public bool IsSensorLocal(string sensorId) => true;
        public bool IsCabinetLocal(string cabinetMac) => true;
        public Task RefreshAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
