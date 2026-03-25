using LowValueCabinet.Application.Common;
using LowValueCabinet.Domain.Entities.Apply;
using LowValueCabinet.Domain.Entities.Integration;
using LowValueCabinet.Domain.Entities.Inventory;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Http;
using System.Text;

namespace LowValueCabinet.Tests;

public class SpdServiceSubmitApplyOrderTests
{
    [Fact]
    public async Task SubmitApplyOrderAsync_WhenSpdReturnsLegacySuccess_RecognizesResultSuccess()
    {
        using var context = CreateDbContext(out var connection);
        using var _ = connection;
        await SeedSubmitOrderDataAsync(context);

        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                "{\"resultSuccess\":true,\"resultMsg\":\"提交成功\",\"resultOBJ\":\"SPD-20260324-001\"}",
                Encoding.UTF8,
                "application/json")
        });

        var service = CreateService(context, handler);

        var order = CreateOrder();
        var item = CreateItem(order.Id);

        var result = await service.SubmitApplyOrderAsync(order, new[] { item });

        Assert.True(result.IsSuccess);
        Assert.Equal("SPD-20260324-001", result.Data);
        Assert.Equal("http://spd.test/admin/foreign/apply/add", handler.LastRequestUri?.ToString());
        Assert.Contains("\"rpId\":5", handler.LastRequestBody);
        Assert.Contains("\"applyType\":1", handler.LastRequestBody);
        Assert.Contains("\"suppliesList\":[", handler.LastRequestBody);
        Assert.Contains("\"spmId\":4", handler.LastRequestBody);
        Assert.Contains("\"spsId\":27", handler.LastRequestBody);
        Assert.Contains("\"hospId\":27", handler.LastRequestBody);
        Assert.Contains("\"subCode\":\"00001-0001\"", handler.LastRequestBody);
        Assert.Contains("\"num\":80", handler.LastRequestBody);
    }

    [Fact]
    public async Task SubmitApplyOrderAsync_WhenSpdReturnsLegacyFailure_UsesResultMsgAsError()
    {
        using var context = CreateDbContext(out var connection);
        using var _ = connection;
        await SeedSubmitOrderDataAsync(context);

        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                "{\"resultSuccess\":false,\"resultMsg\":\"仓库 5 不允许申领\"}",
                Encoding.UTF8,
                "application/json")
        });

        var service = CreateService(context, handler);

        var result = await service.SubmitApplyOrderAsync(CreateOrder(), new[] { CreateItem() });

        Assert.False(result.IsSuccess);
        Assert.Equal("仓库 5 不允许申领", result.ErrorMessage);
    }

    [Fact]
    public async Task SubmitApplyOrderAsync_WhenSpdReturnsHttpFailure_IncludesStatusCodeAndBody()
    {
        using var context = CreateDbContext(out var connection);
        using var _ = connection;
        await SeedSubmitOrderDataAsync(context);

        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("upstream timeout", Encoding.UTF8, "text/plain")
        });

        var service = CreateService(context, handler);

        var result = await service.SubmitApplyOrderAsync(CreateOrder(), new[] { CreateItem() });

        Assert.False(result.IsSuccess);
        Assert.Contains("HTTP 500", result.ErrorMessage);
        Assert.Contains("upstream timeout", result.ErrorMessage);
    }

    [Fact]
    public async Task SubmitApplyOrderAsync_WhenGoodsMissingSpmId_ReturnsValidationErrorBeforeCallingSpd()
    {
        using var context = CreateDbContext(out var connection);
        using var _ = connection;
        await SeedSubmitOrderDataAsync(context);

        var goods = await context.Goods.SingleAsync(g => g.SubCode == "00001-0001");
        goods.SpmId = 0;
        await context.SaveChangesAsync();

        var handler = new StubHttpMessageHandler(_ => throw new InvalidOperationException("不应该调用 SPD"));
        var service = CreateService(context, handler);

        var result = await service.SubmitApplyOrderAsync(CreateOrder(), new[] { CreateItem() });

        Assert.False(result.IsSuccess);
        Assert.Contains("00001-0001: 缺少 SpmId", result.ErrorMessage);
        Assert.Null(handler.LastRequestUri);
    }

    private static SpdService CreateService(AppDbContext context, StubHttpMessageHandler handler)
    {
        var httpClient = new HttpClient(handler);
        var factory = new StubHttpClientFactory(httpClient);

        return new SpdService(
            context,
            NullLogger<SpdService>.Instance,
            Options.Create(new SpdOptions()),
            factory);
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

    private static async Task SeedSubmitOrderDataAsync(AppDbContext context)
    {
        context.IntegrationEndpoints.Add(new IntegrationEndpoint
        {
            Name = "科室申领",
            Url = "http://spd.test/admin/foreign/apply/add",
            IsEnabled = true,
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        });

        context.Goods.Add(new Goods
        {
            SubCode = "00001-0001",
            Name = "低值耗材",
            Spec = "1个/盒",
            SpmId = 4,
            SpsId = 27,
            HospId = 27,
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        });

        await context.SaveChangesAsync();
    }

    private static ApplyOrder CreateOrder()
    {
        return new ApplyOrder
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            Code = "KSSL20260324150000001",
            CabinetGroupId = 1,
            RepositoryId = 5,
            CreatedAt = new DateTime(2026, 3, 24, 15, 0, 0),
            UpdatedAt = new DateTime(2026, 3, 24, 15, 0, 0)
        };
    }

    private static ApplyItem CreateItem(Guid? applyOrderId = null)
    {
        return new ApplyItem
        {
            ApplyOrderId = applyOrderId ?? Guid.Parse("11111111-1111-1111-1111-111111111111"),
            SubCode = "00001-0001",
            GoodsName = "低值耗材",
            Quantity = 80,
            HospId = 27,
            CabinetGroupId = 1,
            RepositoryId = 5
        };
    }

    private sealed class StubHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpClient _httpClient;

        public StubHttpClientFactory(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public HttpClient CreateClient(string name)
        {
            return _httpClient;
        }
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        public string? LastRequestBody { get; private set; }

        public Uri? LastRequestUri { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequestUri = request.RequestUri;
            LastRequestBody = request.Content == null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);

            return _responder(request);
        }
    }
}
