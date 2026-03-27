using LowValueCabinet.Application.Common;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Infrastructure.Services;
using LowValueCabinet.Infrastructure.Workers;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.HttpOverrides;
using NLog;
using NLog.Web;
using System.Diagnostics;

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
    var mvcBuilder = builder.Services.AddControllersWithViews(options =>
    {
        options.Filters.Add<LowValueCabinet.Web.Common.LayoutDataFilter>();
    });
    builder.Services.AddRazorPages();
    if (builder.Environment.IsDevelopment())
    {
        mvcBuilder.AddRazorRuntimeCompilation();
    }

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
        var dbInitializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
        await dbInitializer.EnsureStrategyConfigColumnsAsync();

        var initDefaultEndpoints = builder.Configuration.GetValue<bool>("Startup:InitializeDefaultSpdEndpoints");
        await dbInitializer.EnsureBaseSeedDataAsync(initDefaultEndpoints);
        if (!initDefaultEndpoints)
        {
            logger.Info("已跳过启动期默认SPD端点初始化（Startup:InitializeDefaultSpdEndpoints=false），其余基础种子数据已补齐");
        }

        // ========================================
        // 启动期数据清洗（防止脏数据污染 UI）
        // ========================================
        var weightsFixed = 0;
        var neighborSensorsFixed = 0;
        var neighborSensorsRemoved = 0;

        var weights = await dbContext.Weights.ToListAsync();
        foreach (var w in weights)
        {
            var changed = false;

            if (!TextRules.TryNormalizeMac(w.SensorId, out var normalizedMac))
            {
                w.SensorId = null;
                changed = true;
            }
            else if (w.SensorId != normalizedMac)
            {
                w.SensorId = normalizedMac;
                changed = true;
            }

            var normalizedName = TextRules.NormalizeWeightName(w.Name, w.SensorId);
            if (!string.Equals(w.Name, normalizedName, StringComparison.Ordinal))
            {
                w.Name = normalizedName;
                changed = true;
            }

            if (changed)
            {
                w.UpdatedAt = DateTime.Now;
                weightsFixed++;
            }
        }

        var neighborSensors = await dbContext.NeighborSensors.ToListAsync();
        foreach (var s in neighborSensors)
        {
            // 发现列表必须有合法 MAC，否则直接移除
            if (string.IsNullOrWhiteSpace(s.SensorId) || !TextRules.TryNormalizeMac(s.SensorId, out var normalizedMac))
            {
                dbContext.NeighborSensors.Remove(s);
                neighborSensorsRemoved++;
                continue;
            }

            var changed = false;

            if (s.SensorId != normalizedMac)
            {
                s.SensorId = normalizedMac;
                changed = true;
            }

            var normalizedName = TextRules.NormalizeOptionalName(s.Name);
            if (!string.Equals(s.Name, normalizedName, StringComparison.Ordinal))
            {
                s.Name = normalizedName;
                changed = true;
            }

            if (changed)
            {
                neighborSensorsFixed++;
            }
        }

        if (weightsFixed > 0 || neighborSensorsFixed > 0 || neighborSensorsRemoved > 0)
        {
            await dbContext.SaveChangesAsync();
            logger.Info(
                "启动期数据清洗完成: Weights修复={WeightsFixed}, NeighborSensors修复={SensorsFixed}, NeighborSensors移除={SensorsRemoved}",
                weightsFixed, neighborSensorsFixed, neighborSensorsRemoved);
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

    // ========================================
    // 统一请求调试（支持 MVC 表单和 API）
    // ========================================
    var requestDebugLogger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("RequestDebug");
    app.Use(async (context, next) =>
    {
        var path = context.Request.Path.ToString();
        if (path.StartsWith("/lib/") || path.StartsWith("/css/") || path.StartsWith("/js/") || path.StartsWith("/favicon") || path.StartsWith("/images/"))
        {
            await next();
            return;
        }

        var method = context.Request.Method;
        var query = context.Request.QueryString.HasValue ? context.Request.QueryString.Value : string.Empty;
        var requestId = context.TraceIdentifier;
        var stopwatch = Stopwatch.StartNew();
        string? formSummary = null;

        if (HttpMethods.IsPost(method) && context.Request.HasFormContentType)
        {
            var form = await context.Request.ReadFormAsync();
            var items = form
                .Where(kvp => kvp.Key != "__RequestVerificationToken")
                .Select(kvp =>
                {
                    var value = ShouldMaskField(kvp.Key)
                        ? "***"
                        : TruncateForLog(kvp.Value.ToString(), 80);
                    return $"{kvp.Key}={value}";
                })
                .Take(12)
                .ToArray();
            formSummary = string.Join("&", items);
        }

        context.Response.OnStarting(() =>
        {
            var routeValues = context.GetRouteData().Values;
            var controller = routeValues.TryGetValue("controller", out var c) ? c?.ToString() ?? string.Empty : string.Empty;
            var action = routeValues.TryGetValue("action", out var a) ? a?.ToString() ?? string.Empty : string.Empty;

            context.Response.Headers["X-Debug-Request-Id"] = requestId;
            context.Response.Headers["X-Debug-Controller"] = controller;
            context.Response.Headers["X-Debug-Action"] = action;

            return Task.CompletedTask;
        });

        await next();
        stopwatch.Stop();

        var statusCode = context.Response.StatusCode;
        var endpoint = context.GetEndpoint()?.DisplayName ?? "(no-endpoint)";

        if (!string.IsNullOrWhiteSpace(formSummary))
        {
            requestDebugLogger.LogInformation(
                "REQ {RequestId} {Method} {Path}{Query} => {StatusCode} ({ElapsedMs}ms) {Endpoint} | FORM {FormSummary}",
                requestId,
                method,
                path,
                query,
                statusCode,
                stopwatch.ElapsedMilliseconds,
                endpoint,
                formSummary);
        }
        else
        {
            requestDebugLogger.LogInformation(
                "REQ {RequestId} {Method} {Path}{Query} => {StatusCode} ({ElapsedMs}ms) {Endpoint}",
                requestId,
                method,
                path,
                query,
                statusCode,
                stopwatch.ElapsedMilliseconds,
                endpoint);
        }
    });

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

static string TruncateForLog(string value, int maxLength)
{
    if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
    {
        return value;
    }

    return value[..maxLength] + "...";
}

static bool ShouldMaskField(string key)
{
    if (string.IsNullOrWhiteSpace(key))
    {
        return false;
    }

    var normalizedKey = key.ToLowerInvariant();
    return normalizedKey.Contains("password")
        || normalizedKey.Contains("pwd")
        || normalizedKey.Contains("secret")
        || normalizedKey.Contains("token")
        || normalizedKey.Contains("apikey")
        || normalizedKey.Contains("api_key");
}
