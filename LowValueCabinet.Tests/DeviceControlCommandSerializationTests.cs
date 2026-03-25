using System.Text.Json;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Inventory;
using LowValueCabinet.Domain.Entities.Settings;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace LowValueCabinet.Tests;

public class DeviceControlCommandSerializationTests
{
    [Fact]
    public async Task BroadcastDiscoverCabinetsAsync_OnlyPublishesMeshBroadcast()
    {
        using var context = CreateDbContext();
        var mqttService = new FakeMqttService();

        var service = CreateService(context, mqttService);

        var result = await service.BroadcastDiscoverCabinetsAsync();

        Assert.True(result.IsSuccess);
        Assert.Single(mqttService.PublishedMessages);

        var message = mqttService.PublishedMessages[0];
        Assert.Equal("meshMsg/to/broadcast", message.Topic);

        using var doc = JsonDocument.Parse(message.Payload);
        var root = doc.RootElement;
        Assert.Equal("getCabinetInfo", root.GetProperty("msgType").GetString());
        Assert.Equal("broadcast", root.GetProperty("cabinetMac").GetString());
    }

    [Fact]
    public async Task BroadcastDiscoverCabinetsCompatAsync_OnlyPublishesTopCommand()
    {
        using var context = CreateDbContext();
        var mqttService = new FakeMqttService();

        var service = CreateService(context, mqttService);

        var result = await service.BroadcastDiscoverCabinetsCompatAsync();

        Assert.True(result.IsSuccess);
        Assert.Single(mqttService.PublishedMessages);

        var message = mqttService.PublishedMessages[0];
        Assert.Equal("topCommand", message.Topic);
        Assert.Equal("{'command':'getCabinetInfo'}", message.Payload);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SetBackLightAsync_AlwaysIncludesBackLightMode(bool lightOn)
    {
        using var context = CreateDbContext();
        var mqttService = new FakeMqttService();

        var service = CreateService(context, mqttService);
        var cabinetMac = "80:64:6F:B1:16:81";

        var result = await service.SetBackLightAsync(cabinetMac, lightOn);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, mqttService.PublishedMessages.Count);

        foreach (var message in mqttService.PublishedMessages)
        {
            Assert.Equal($"meshMsg/to/{cabinetMac}", message.Topic);

            using var doc = JsonDocument.Parse(message.Payload.Trim());
            var root = doc.RootElement;

            Assert.Equal("setWeightInfo", root.GetProperty("msgType").GetString());
            Assert.Equal(cabinetMac, root.GetProperty("cabinetMac").GetString());
            Assert.Equal("broadcast", root.GetProperty("sensorid").GetString());
            Assert.Equal(lightOn, root.GetProperty("backLightMode").GetBoolean());
        }
    }

    [Fact]
    public async Task RebootCabinetAsync_IncludesBroadcastSensorId_ForBothCommands()
    {
        using var context = CreateDbContext();
        var mqttService = new FakeMqttService();

        var service = CreateService(context, mqttService);
        var cabinetMac = "80:64:6F:B1:16:81";

        var result = await service.RebootCabinetAsync(cabinetMac);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, mqttService.PublishedMessages.Count);

        var first = mqttService.PublishedMessages[0];
        var second = mqttService.PublishedMessages[1];

        Assert.Equal($"meshMsg/to/{cabinetMac}", first.Topic);
        Assert.Equal($"meshMsg/to/{cabinetMac}", second.Topic);

        using var doc1 = JsonDocument.Parse(first.Payload);
        var payload1 = doc1.RootElement;
        Assert.Equal("meshNodeReboot", payload1.GetProperty("msgType").GetString());
        Assert.Equal(cabinetMac, payload1.GetProperty("cabinetMac").GetString());
        Assert.Equal("broadcast", payload1.GetProperty("sensorid").GetString());

        using var doc2 = JsonDocument.Parse(second.Payload);
        var payload2 = doc2.RootElement;
        Assert.Equal("sUartGateNodeReboot", payload2.GetProperty("msgType").GetString());
        Assert.Equal(cabinetMac, payload2.GetProperty("cabinetMac").GetString());
        Assert.Equal("broadcast", payload2.GetProperty("sensorid").GetString());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task SetCabinetScreenAsync_UsesBroadcastSensorId_AndAlwaysIncludesPage(int screenPage)
    {
        using var context = CreateDbContext();
        var mqttService = new FakeMqttService();
        var cabinet = await SeedCabinetAsync(context, "80:64:6F:B1:16:81");

        var service = CreateService(context, mqttService);

        var result = await service.SetCabinetScreenAsync(cabinet.Id, screenPage);

        Assert.True(result.IsSuccess);
        Assert.Single(mqttService.PublishedMessages);

        var message = mqttService.PublishedMessages[0];
        Assert.Equal($"meshMsg/to/{cabinet.SdCode}", message.Topic);

        using var doc = JsonDocument.Parse(message.Payload);
        var root = doc.RootElement;
        Assert.Equal("setWeightInfo", root.GetProperty("msgType").GetString());
        Assert.Equal(cabinet.SdCode, root.GetProperty("cabinetMac").GetString());
        Assert.Equal("broadcast", root.GetProperty("sensorid").GetString());
        Assert.Equal(screenPage, root.GetProperty("page").GetInt32());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task SetWeightScreenAsync_UsesSensorId_AndPersistsShowScreen(int screenPage)
    {
        using var context = CreateDbContext();
        var mqttService = new FakeMqttService();
        var cabinet = await SeedCabinetAsync(context, "80:64:6F:B1:16:81");
        var weight = new Weight
        {
            CabinetId = cabinet.Id,
            Name = "A1-01",
            SensorId = "AA:BB:CC:DD:EE:FF",
            ShowScreen = 1 - screenPage
        };

        context.Weights.Add(weight);
        await context.SaveChangesAsync();

        var service = CreateService(context, mqttService);

        var result = await service.SetWeightScreenAsync(weight.Id, screenPage);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, mqttService.PublishedMessages.Count);

        Assert.Equal($"weightInfoValue/{cabinet.SdCode}", mqttService.PublishedMessages[0].Topic);
        Assert.Equal($"meshMsg/to/{cabinet.SdCode}", mqttService.PublishedMessages[1].Topic);

        foreach (var message in mqttService.PublishedMessages)
        {
            using var doc = JsonDocument.Parse(message.Payload);
            var root = doc.RootElement;
            Assert.Equal("setWeightInfo", root.GetProperty("msgType").GetString());
            Assert.Equal(cabinet.SdCode, root.GetProperty("cabinetMac").GetString());
            Assert.Equal(weight.SensorId, root.GetProperty("sensorid").GetString());
            Assert.Equal(screenPage, root.GetProperty("page").GetInt32());
        }

        var updatedWeight = await context.Weights.FindAsync(weight.Id);
        Assert.NotNull(updatedWeight);
        Assert.Equal(screenPage, updatedWeight!.ShowScreen);
    }

    private static DeviceControlService CreateService(AppDbContext context, FakeMqttService mqttService)
    {
        return new DeviceControlService(
            context,
            NullLogger<DeviceControlService>.Instance,
            mqttService,
            new FakeCentralMqttClient(),
            new FakeRouteCacheService(),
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

    private static async Task<Cabinet> SeedCabinetAsync(AppDbContext context, string cabinetMac)
    {
        var group = new CabinetGroup
        {
            Name = "测试货架组",
            IsActive = true
        };
        context.CabinetGroups.Add(group);
        await context.SaveChangesAsync();

        var cabinet = new Cabinet
        {
            CabinetGroupId = group.Id,
            Name = "测试货柜",
            SdCode = cabinetMac,
            BroadcastMac = "FF:EE:DD:CC:BB:AA"
        };
        context.Cabinets.Add(cabinet);
        await context.SaveChangesAsync();

        return cabinet;
    }

    private sealed record PublishedMessage(string Topic, string Payload);

    private sealed class FakeMqttService : IMqttService
    {
        public List<PublishedMessage> PublishedMessages { get; } = new();

        public bool IsAvailable => true;

        public string? LastError => null;

        public Task StartAsync(MqttSettings settings)
        {
            return Task.CompletedTask;
        }

        public Task StopAsync()
        {
            return Task.CompletedTask;
        }

        public Task RestartAsync(MqttSettings settings)
        {
            return Task.CompletedTask;
        }

        public Task<Result> PublishAsync(string topic, string payload)
        {
            PublishedMessages.Add(new PublishedMessage(topic, payload));
            return Task.FromResult(Result.Success());
        }

        public Task<Result> PublishWithRetryAsync(string topic, string payload, int retryCount = 2)
        {
            PublishedMessages.Add(new PublishedMessage(topic, payload));
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class FakeCentralMqttClient : ICentralMqttClient
    {
        public bool IsConnected => false;

        public bool IsEnabled => false;

        public string? LastError => null;

        public Task ConnectAsync(MqttSettings settings, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        public Task DisconnectAsync()
        {
            return Task.CompletedTask;
        }

        public Task RestartAsync(MqttSettings settings, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        public Task PublishUpstreamAsync(string topic, string payload, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        public Task PublishDownstreamAsync(string targetHostIp, string topic, string payload, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        public Task PublishDownstreamRequestAsync(string targetCabinetMac, string topic, string payload, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
    }

    private sealed class FakeRouteCacheService : IRouteCacheService
    {
        public Task<string?> GetSensorActualHostAsync(string sensorId)
        {
            return Task.FromResult<string?>(null);
        }

        public Task<string?> GetCabinetActualHostAsync(string cabinetMac)
        {
            return Task.FromResult<string?>(null);
        }

        public Task RefreshCacheAsync(CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        public void UpdateSensorActualHost(string sensorId, string actualHostIp)
        {
        }

        public void UpdateCabinetActualHost(string cabinetMac, string actualHostIp)
        {
        }
    }

    private sealed class FakeLocalOwnershipCache : ILocalOwnershipCache
    {
        public bool IsSensorLocal(string sensorId)
        {
            return true;
        }

        public bool IsCabinetLocal(string cabinetMac)
        {
            return true;
        }

        public Task RefreshAsync(CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
    }
}
