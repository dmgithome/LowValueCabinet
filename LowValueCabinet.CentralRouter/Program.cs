using LowValueCabinet.CentralRouter.Data;
using LowValueCabinet.CentralRouter.Endpoints;
using LowValueCabinet.CentralRouter.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// 配置
builder.Services.Configure<MqttOptions>(builder.Configuration.GetSection("Mqtt"));
builder.Services.Configure<RouterOptions>(builder.Configuration.GetSection("Router"));
builder.Services.Configure<ApiAuthOptions>(builder.Configuration.GetSection("ApiAuth"));

// 数据库
builder.Services.AddDbContext<RouterDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

// 服务
builder.Services.AddSingleton<MqttClientService>();
builder.Services.AddScoped<RouterService>();
builder.Services.AddHostedService<MqttRouterHostedService>();

var app = builder.Build();

// 数据库创建/升级（兼容早期 EnsureCreated 版本的老库）
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<RouterDbContext>();
    db.Database.EnsureCreated();
    await RouterDbSchema.EnsureUpgradedAsync(db);
}

// API 端点
app.MapRoutesEndpoints();

app.Run();

/// <summary>
/// MQTT 配置
/// </summary>
public class MqttOptions
{
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1883;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string ClientId { get; set; } = "CentralRouter";
}

/// <summary>
/// 路由配置
/// </summary>
public class RouterOptions
{
    public string UpstreamTopicPattern { get; set; } = "cabinet/+/upstream/#";
    public string DownstreamTopicTemplate { get; set; } = "cabinet/{targetHost}/downstream/{msgType}";
}

/// <summary>
/// API 鉴权配置
/// </summary>
public class ApiAuthOptions
{
    public string ApiKey { get; set; } = string.Empty;
}
