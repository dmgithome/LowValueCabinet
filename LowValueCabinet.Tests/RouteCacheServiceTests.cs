using System.Net;
using System.Text;
using LowValueCabinet.Domain.Entities.Settings;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace LowValueCabinet.Tests;

public class RouteCacheServiceTests
{
    [Fact]
    public async Task RefreshCacheAsync_WhenActualHostBecomesEmpty_ClearsStaleMappings()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var responses = new Queue<HttpResponseMessage>(new[]
        {
            CreateJsonResponse("""
                               {
                                 "sensors": [
                                   { "sensorId": "AA:BB:CC:DD:EE:FF", "ownerHostIp": "OWNER", "actualHostIp": "REMOTE-1" }
                                 ],
                                 "cabinets": [
                                   { "cabinetMac": "11:22:33:44:55:66", "ownerHostIp": "OWNER", "actualHostIp": "REMOTE-1" }
                                 ]
                               }
                               """),
            CreateJsonResponse("""
                               {
                                 "sensors": [
                                   { "sensorId": "AA:BB:CC:DD:EE:FF", "ownerHostIp": "OWNER", "actualHostIp": null }
                                 ],
                                 "cabinets": [
                                   { "cabinetMac": "11:22:33:44:55:66", "ownerHostIp": "OWNER", "actualHostIp": null }
                                 ]
                               }
                               """)
        });

        var httpClientFactory = new StubHttpClientFactory(new SequenceHttpMessageHandler(responses));

        using var provider = new ServiceCollection()
            .AddDbContext<AppDbContext>(options => options.UseSqlite(connection))
            .AddSingleton<IHttpClientFactory>(httpClientFactory)
            .BuildServiceProvider();

        using (var seedScope = provider.CreateScope())
        {
            var context = seedScope.ServiceProvider.GetRequiredService<AppDbContext>();
            await context.Database.EnsureCreatedAsync();
            context.MqttSettings.Add(new MqttSettings
            {
                CentralEnabled = true,
                LocalHostIp = "192.168.2.10",
                SyncApiUrl = "http://central.test/api/routes/sync"
            });
            await context.SaveChangesAsync();
        }

        var routeCache = new TestableRouteCacheService(
            NullLogger<RouteCacheService>.Instance,
            provider.GetRequiredService<IServiceScopeFactory>(),
            httpClientFactory,
            "NODE-1");

        await routeCache.RefreshCacheAsync();
        Assert.Equal("REMOTE-1", await routeCache.GetSensorActualHostAsync("aa:bb:cc:dd:ee:ff"));
        Assert.Equal("REMOTE-1", await routeCache.GetCabinetActualHostAsync("11:22:33:44:55:66"));

        await routeCache.RefreshCacheAsync();
        Assert.Null(await routeCache.GetSensorActualHostAsync("AA:BB:CC:DD:EE:FF"));
        Assert.Null(await routeCache.GetCabinetActualHostAsync("11:22:33:44:55:66"));
    }

    private static HttpResponseMessage CreateJsonResponse(string json)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }

    private sealed class TestableRouteCacheService : RouteCacheService
    {
        private readonly string _nodeId;

        public TestableRouteCacheService(
            Microsoft.Extensions.Logging.ILogger<RouteCacheService> logger,
            IServiceScopeFactory scopeFactory,
            IHttpClientFactory httpClientFactory,
            string nodeId)
            : base(logger, scopeFactory, httpClientFactory)
        {
            _nodeId = nodeId;
        }

        protected override string? ResolveLocalNodeId(string? localHostIp)
        {
            return _nodeId;
        }
    }

    private sealed class StubHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpClient _httpClient;

        public StubHttpClientFactory(HttpMessageHandler handler)
        {
            _httpClient = new HttpClient(handler);
        }

        public HttpClient CreateClient(string name) => _httpClient;
    }

    private sealed class SequenceHttpMessageHandler : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses;

        public SequenceHttpMessageHandler(Queue<HttpResponseMessage> responses)
        {
            _responses = responses;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_responses.Count == 0)
            {
                throw new InvalidOperationException("没有可用的模拟响应。");
            }

            return Task.FromResult(_responses.Dequeue());
        }
    }
}
