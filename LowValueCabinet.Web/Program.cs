using LowValueCabinet.Application.Common;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Infrastructure.Services;
using LowValueCabinet.Infrastructure.Workers;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.HttpOverrides;
using NLog;
using NLog.Web;

// ========================================
// NLog 初始化
// ========================================
var logger = LogManager.Setup().LoadConfigurationFromAppSettings().GetCurrentClassLogger();

try
{
    logger.Info("低值货架系统启动中...");

    var builder = WebApplication.CreateBuilder(args);

    // ========================================
    // NLog 集成
    // ========================================
    builder.Logging.ClearProviders();
    builder.Host.UseNLog();

    // ========================================
    // 配置管理（Options 模式）
    // ========================================
builder.Services.Configure<ConnectionStringsOptions>(
        builder.Configuration.GetSection(ConnectionStringsOptions.SectionName));
    builder.Services.Configure<SpdOptions>(
        builder.Configuration.GetSection(SpdOptions.SectionName));
    builder.Services.Configure<CentralDbOptions>(
        builder.Configuration.GetSection(CentralDbOptions.SectionName));
    builder.Services.Configure<JobsOptions>(
        builder.Configuration.GetSection(JobsOptions.SectionName));
    builder.Services.Configure<CentralMonitoringOptions>(
        builder.Configuration.GetSection(CentralMonitoringOptions.SectionName));

    // ========================================
    // 数据库配置
    // ========================================
    builder.Services.AddDbContext<AppDbContext>(options =>
        options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

    // ========================================
    // 服务注册
    // ========================================
    builder.Services.AddControllersWithViews();
    builder.Services.AddRazorPages();

    // 业务服务
    builder.Services.AddScoped<IMonitoringPoolService, MonitoringPoolService>();
    builder.Services.AddScoped<IMonitoringStateMachineService, MonitoringStateMachineService>();
    builder.Services.AddScoped<IInventoryUpdateUseCase, InventoryUpdateUseCase>();
    builder.Services.AddScoped<ICabinetService, CabinetService>();
    builder.Services.AddScoped<ISpdService, SpdService>();
    builder.Services.AddScoped<IApplyService, ApplyService>();

    // 单例服务（需要跨请求保持状态）
    builder.Services.AddSingleton<IReplenishDetector, ReplenishDetector>();
    builder.Services.AddSingleton<MqttService>();
    builder.Services.AddSingleton<IMqttService>(sp => sp.GetRequiredService<MqttService>());
    builder.Services.AddSingleton<IGoodsNumChangedService, GoodsNumChangedService>();
    builder.Services.AddSingleton<CentralMqttClient>();
    builder.Services.AddSingleton<ICentralMqttClient>(sp => sp.GetRequiredService<CentralMqttClient>());
    builder.Services.AddSingleton<IRouteCacheService, RouteCacheService>();
    builder.Services.AddSingleton<ILocalOwnershipCache, LocalOwnershipCache>();
    builder.Services.AddSingleton<DeviceActivityTracker>();
    builder.Services.AddSingleton<IMqttInboundService, MqttInboundService>();
    builder.Services.AddScoped<IMqttSettingsService, MqttSettingsService>();

    // 依赖 IReplenishDetector 的服务需要在其后注册
    builder.Services.AddScoped<IInventoryService, InventoryService>();
    builder.Services.AddScoped<IDeviceControlService, DeviceControlService>();
    builder.Services.AddScoped<IConnectStateService, ConnectStateService>();
    builder.Services.AddScoped<IReportDataService, ReportDataService>();
    builder.Services.AddScoped<DatabaseInitializer>();

// HttpClient
    builder.Services.AddHttpClient("Spd", client =>
    {
        client.Timeout = TimeSpan.FromSeconds(30);
    });
    builder.Services.AddHttpClient();

    // 后台任务
    builder.Services.AddHostedService<MqttHostedService>();
    builder.Services.AddHostedService<CentralBridgeHostedService>();
    builder.Services.AddHostedService<CentralHeartbeatWorker>();
    builder.Services.AddHostedService<SyncDataWorker>();
    builder.Services.AddHostedService<AutoApplyWorker>();
    builder.Services.AddHostedService<ConnectStateWorker>();
    builder.Services.AddHostedService<ReportDataWorker>();

    var app = builder.Build();

    app.UseForwardedHeaders(new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
    });

    // ========================================
    // 数据库初始化
    // ========================================
    using (var scope = app.Services.CreateScope())
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.MigrateAsync();

        var initDefaultEndpoints = builder.Configuration.GetValue<bool>("Startup:InitializeDefaultSpdEndpoints");
        if (initDefaultEndpoints)
        {
            var dbInitializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
            await dbInitializer.InitializeDefaultEndpointsAsync();
        }
        else
        {
            logger.Info("已跳过启动期默认SPD端点初始化（Startup:InitializeDefaultSpdEndpoints=false）");
        }
    }

    var ownershipCache = app.Services.GetRequiredService<ILocalOwnershipCache>();
    await ownershipCache.RefreshAsync();

    // ========================================
    // 异常处理中间件
    // ========================================
    if (app.Environment.IsDevelopment())
    {
        app.UseDeveloperExceptionPage();
    }
    else
    {
        app.UseExceptionHandler("/Home/Error");
        app.UseHsts();
    }

    // ========================================
    // HTTP 管道配置
    // ========================================
    app.UseHttpsRedirection();
    app.UseStaticFiles();

    app.UseRouting();

    app.UseAuthorization();

    // ========================================
    // 路由配置
    // ========================================
    app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}");

    app.MapRazorPages();

    logger.Info("低值货架系统启动完成");
    app.Run();
}
catch (Exception ex)
{
    logger.Error(ex, "低值货架系统启动失败");
    throw;
}
finally
{
    LogManager.Shutdown();
}
