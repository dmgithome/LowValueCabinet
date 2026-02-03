# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 项目概览
- 技术栈：.NET 8 / ASP.NET Core MVC（主入口：`LowValueCabinet.Web`）
- 解决方案文件：`LowValueCabinet.sln`
- 分层结构：`Domain` / `Application` / `Infrastructure` / `Web`（`Web` 是组合根，负责 DI/路由/HostedService 装配）

## 常用命令（在仓库根目录执行）

### 还原依赖 / 构建
```bash
# 还原依赖

dotnet restore "LowValueCabinet.sln"

# 构建

dotnet build "LowValueCabinet.sln"
```

### 运行 Web（MVC）
```bash
# 使用 launch profile（包含端口与环境变量）

dotnet run --project "LowValueCabinet.Web/LowValueCabinet.Web.csproj" --launch-profile "https"
```
- 默认地址来自 `LowValueCabinet.Web/Properties/launchSettings.json`：
  - HTTP: `http://localhost:5193`
  - HTTPS: `https://localhost:7071`

### 数据库（EF Core + SQLite）
- 连接串位置：`LowValueCabinet.Web/appsettings.json` → `ConnectionStrings:DefaultConnection`
  - 默认指向 `LowValueCabinet.Web/db/lvcabinet.db`
- 启动时自动迁移：`LowValueCabinet.Web/Program.cs` 会执行 `dbContext.Database.MigrateAsync()`
- `dotnet-ef` 通过本地工具清单提供：`.config/dotnet-tools.json`

```bash
# 安装本仓库声明的 dotnet 工具（含 dotnet-ef）

dotnet tool restore

# 应用迁移到数据库（显式执行；通常启动时也会自动跑）

dotnet ef database update \
  --project "LowValueCabinet.Infrastructure/LowValueCabinet.Infrastructure.csproj" \
  --startup-project "LowValueCabinet.Web/LowValueCabinet.Web.csproj"

# 新增迁移（迁移位于 LowValueCabinet.Infrastructure/Migrations）

dotnet ef migrations add "<Name>" \
  --project "LowValueCabinet.Infrastructure/LowValueCabinet.Infrastructure.csproj" \
  --startup-project "LowValueCabinet.Web/LowValueCabinet.Web.csproj"
```

### 测试
- 当前仓库未发现测试工程（未匹配到 `*Tests*.csproj`）。
```bash
# 仍可用于验证是否能完整编译

dotnet test "LowValueCabinet.sln"
```
- 若后续添加测试项目，可用 `--filter` 跑单个测试（示例，需按实际命名调整）：
```bash

dotnet test "Path/To/Your.Tests.csproj" --filter "FullyQualifiedName~Namespace.ClassName.TestName"
```

### Lint / Format
- 未发现仓库级的 lint/format 工具配置（未找到 `.editorconfig` / `Directory.Build.props`，`.config/dotnet-tools.json` 仅声明了 `dotnet-ef`）。
- 目前等价的“质量门槛”主要来自 `dotnet build` / `dotnet test` 的编译与告警。

## 架构与关键数据流（大图）

### 分层依赖方向（别搞反）
- `LowValueCabinet.Domain`：领域实体/枚举/通用结果类型（不依赖其他项目）
- `LowValueCabinet.Application`：用例层抽象（接口、DTO、配置 Options）；依赖 `Domain`
- `LowValueCabinet.Infrastructure`：技术实现（EF Core、外部集成、后台任务）；依赖 `Application` + `Domain`
- `LowValueCabinet.Web`：ASP.NET Core MVC UI/API 层；依赖 `Application` + `Infrastructure`

### 组合根 / 启动流程
- `LowValueCabinet.Web/Program.cs`
  1) 绑定配置 Options：`ConnectionStrings` / `Mqtt` / `Spd` / `CentralDb` / `Jobs`（类型在 `LowValueCabinet.Application/Common/ConfigurationOptions.cs`）
  2) 注册 `AppDbContext`（SQLite）：`LowValueCabinet.Infrastructure/Data/AppDbContext.cs`
  3) 注册业务服务实现：`LowValueCabinet.Infrastructure/Services/*.cs`（通过 `LowValueCabinet.Application/Interfaces/*.cs` 暴露）
  4) 注册后台任务：`LowValueCabinet.Infrastructure/Workers/*.cs`
  5) 启动时：自动执行迁移；默认不初始化 SPD 端点（受 `Startup:InitializeDefaultSpdEndpoints` 开关控制）

### 数据存储（SQLite）
- DbContext：`LowValueCabinet.Infrastructure/Data/AppDbContext.cs`
  - 核心实体：`Goods`、`CabinetGroup`、`Cabinet`、`Weight`、`MonitoringItem/MonitoringStrategy`、`ApplyOrder`、`IntegrationEndpoint`、`UpdateCursor` 等
- 迁移：`LowValueCabinet.Infrastructure/Migrations/`

### 关键业务流

1) 传感器库存更新（设备推送 → 防抖 → 写库 → 监控/对外通知）
- API 入口：`LowValueCabinet.Web/Controllers/Api/InventoryController.cs`
  - `POST /api/Inventory/update`：称重设备推送 `SensorId/Total/TotalWeight`
  - 实际处理：`GoodsNumChangedService` 负责防抖合并；核心库存写库/监控/补货由 `InventoryUpdateUseCase`（唯一入口）完成
- 实现：`LowValueCabinet.Infrastructure/Services/GoodsNumChangedService.cs`
  - 用例：`LowValueCabinet.Infrastructure/Services/InventoryUpdateUseCase.cs`

2) SPD 集成（HTTP 同步 + 手动触发）
- 后台周期同步：`LowValueCabinet.Infrastructure/Workers/SyncDataWorker.cs`（受 `Spd:Enabled` 与 `Spd:SyncIntervalMinutes` 控制）
- 实现：`LowValueCabinet.Infrastructure/Services/SpdService.cs`
  - 端点 URL：优先从 DB 表 `IntegrationEndpoints` 读取；找不到时回退到 `SpdOptions` 里的默认 URL 拼接
- 手动触发 API：`LowValueCabinet.Web/Controllers/Api/SpdApiController.cs`
- 端点预置：`LowValueCabinet.Infrastructure/Services/DatabaseInitializer.cs`

3) MQTT（内嵌 Broker）
- 启动托管服务：`LowValueCabinet.Infrastructure/Workers/MqttHostedService.cs`（受 `Mqtt:Enabled` 控制）
- 实现：`LowValueCabinet.Infrastructure/Services/MqttService.cs`（MQTTnet Server，默认端口来自配置）
  - 本地开发如果 1883 端口冲突：在 `LowValueCabinet.Web/appsettings.json` 调整端口或禁用。

4) 其他后台任务
- 自动申领：`LowValueCabinet.Infrastructure/Workers/AutoApplyWorker.cs`
- 连接状态巡检：`LowValueCabinet.Infrastructure/Workers/ConnectStateWorker.cs`（受 `Jobs:ConnectStateCheckEnabled`/interval 控制）
- 中心库上报：`LowValueCabinet.Infrastructure/Workers/ReportDataWorker.cs`（受 `CentralDb:Enabled`/`ReportUrl` 控制）

## Web 层结构（只写你真需要知道的）
- Controllers：`LowValueCabinet.Web/Controllers/`（含 `Controllers/Api`）
- Views：`LowValueCabinet.Web/Views/`
- 静态资源：`LowValueCabinet.Web/wwwroot/`

## 日志
- 配置：`LowValueCabinet.Web/nlog.config`
- 文件日志目录：`LowValueCabinet.Web/log/`（按日期滚动）

---

## SQLite 编码规范（防止数据库锁死）

### 核心原则

**1. 连接管理三大铁律**
- ✅ 每个异步操作独立管理 DbContext 实例
- ✅ 使用完立即 Dispose（通过 `using` 语句）
- ✅ 避免在多线程间共享 DbContext

**2. 事务处理黄金法则**
```csharp
// ❌ 错误示范：长时间持有事务
using var context = new AppDbContext(options);
using var transaction = await context.Database.BeginTransactionAsync();
// ... 执行耗时操作，长时间持有锁 ...
Thread.Sleep(10000); // 危险！
await transaction.CommitAsync();

// ✅ 正确示范：事务内只做数据库操作
using var context = new AppDbContext(options);
var result = ProcessHeavyComputation(); // 先完成耗时操作
using var transaction = await context.Database.BeginTransactionAsync();
try
{
    await context.Users.AddAsync(new User { Name = result });
    await context.SaveChangesAsync();
    await transaction.CommitAsync();
}
catch
{
    await transaction.RollbackAsync();
    throw;
}
```

### EF Core 最佳实践

**规范 1：启用 WAL 模式（Program.cs 配置）**
```csharp
builder.Services.AddDbContext<AppDbContext>(options =>
{
    options.UseSqlite(
        connectionString,
        sqliteOptions => sqliteOptions.CommandTimeout(30)
    );
});

// 在 AppDbContext.OnConfiguring 中设置
protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
{
    if (!optionsBuilder.IsConfigured)
    {
        optionsBuilder.UseSqlite("Data Source=lvcabinet.db");
    }

    // 启用 WAL 和优化参数
    var connection = Database.GetDbConnection();
    connection.Open();
    using var command = connection.CreateCommand();
    command.CommandText = @"
        PRAGMA journal_mode=WAL;
        PRAGMA synchronous=NORMAL;
        PRAGMA busy_timeout=30000;
        PRAGMA foreign_keys=ON;
    ";
    command.ExecuteNonQuery();
}
```

**规范 2：使用 Scoped DbContext**
```csharp
// ✅ Controller/Service 中通过 DI 注入
public class InventoryController : ControllerBase
{
    private readonly AppDbContext _context;

    public InventoryController(AppDbContext context)
    {
        _context = context; // 请求结束自动 Dispose
    }

    public async Task<IActionResult> UpdateInventory(UpdateRequest request)
    {
        // 事务要短小精悍
        await _context.Database.BeginTransactionAsync();
        try
        {
            var item = await _context.Goods.FindAsync(request.Id);
            item.Quantity = request.Quantity;
            await _context.SaveChangesAsync();
            await _context.Database.CommitTransactionAsync();
            return Ok();
        }
        catch
        {
            await _context.Database.RollbackTransactionAsync();
            throw;
        }
    }
}
```

**规范 3：后台服务使用 IServiceScopeFactory**
```csharp
// ✅ BackgroundService/HostedService 中创建独立 Scope
public class SyncDataWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;

    public SyncDataWorker(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            // 每次循环创建新的 Scope 和 DbContext
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            try
            {
                // 执行数据库操作
                var data = await context.Goods.ToListAsync(stoppingToken);
                // ... 处理数据 ...
            }
            catch (Exception ex)
            {
                // 处理异常
            }
            // Scope 结束时自动释放 DbContext

            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        }
    }
}
```

**规范 4：批量操作优化**
```csharp
// ❌ 错误：循环中多次 SaveChanges
foreach (var item in items)
{
    context.Goods.Add(item);
    await context.SaveChangesAsync(); // 每次都获取写锁！
}

// ✅ 正确：批量提交
context.Goods.AddRange(items);
await context.SaveChangesAsync(); // 只获取一次写锁

// ✅ 超大批量分批处理（避免长时间锁定）
const int batchSize = 100;
for (int i = 0; i < items.Count; i += batchSize)
{
    var batch = items.Skip(i).Take(batchSize);
    context.Goods.AddRange(batch);
    await context.SaveChangesAsync();
}
```

### 完整检查清单

```
✅ DbContext 配置中启用 WAL 模式（journal_mode=WAL）
✅ 设置 busy_timeout 至少 30 秒
✅ Controller/Service 通过 DI 使用 Scoped DbContext
✅ BackgroundService 使用 IServiceScopeFactory 创建独立 Scope
✅ 事务内只做数据库操作，不做耗时计算
✅ 批量操作使用 AddRange/UpdateRange 减少 SaveChanges 次数
✅ 捕获 DbUpdateException 处理并发冲突
✅ 避免在 Dispose 后访问 DbContext
✅ 迁移操作（Migrate）在启动时执行，不在运行时频繁调用
✅ 使用 AsNoTracking() 优化只读查询性能
```

### 调试锁问题

```csharp
// 启用 EF Core 敏感数据日志（仅开发环境）
builder.Services.AddDbContext<AppDbContext>(options =>
{
    options.UseSqlite(connectionString)
           .EnableSensitiveDataLogging()  // 显示参数值
           .EnableDetailedErrors();        // 详细错误信息
});

// 检查数据库连接状态
var canConnect = await context.Database.CanConnectAsync();
if (!canConnect)
{
    _logger.LogError("无法连接到数据库");
}

// 检查待处理的迁移
var pendingMigrations = await context.Database.GetPendingMigrationsAsync();
if (pendingMigrations.Any())
{
    _logger.LogWarning("存在未应用的迁移: {Migrations}",
        string.Join(", ", pendingMigrations));
}
```

### 导致锁死的三大常见错误

1. **忘记 Dispose DbContext**（Scoped 生命周期管理不当）
2. **多个后台服务共享同一个 DbContext 实例**（违反线程安全）
3. **事务中执行长时间 I/O 或计算**（阻塞其他写操作）

遵循以上规范，SQLite 锁死问题将不会出现！

### SQLite 常见问题速查
1. **缺失索引**：没有为常用查询字段（如外键）建索引会导致全表扫描，造成响应时间暴涨。创建复合索引时要遵循最左前缀规则。
2. **SELECT * 与 N+1 查询**：返回不需要的列浪费 IO；在多条记录上逐一查询外键会放大延迟，优先使用 JOIN 一次取齐。
3. **数据类型混用**：SQLite 只有几种内部类型，日期建议统一用 UNIX 时间戳，布尔用 0/1 并配合 CHECK，避免字符串与整数混写造成排序与比较异常。
4. **写入并发限制**：即使启用 WAL，仍只能有一个写事务。高并发写操作需要串行化或迁移到 PostgreSQL/MySQL，避免多个后台任务长时间持锁。
5. **外键与 ALTER TABLE 限制**：每次连接都要 `PRAGMA foreign_keys = ON`；SQLite 不支持 DROP COLUMN/ADD CONSTRAINT，复杂变更需新建表+拷贝数据。
6. **维护与备份**：删除数据不会自动收回空间，需定期 `VACUUM`；启用 WAL 后务必 checkpoint 并备份 `.db` + `-wal`/`-shm` 文件，未 checkpoint 的 WAL 会阻止复制。

了解这些常见问题后，再遇到数据库异常就能迅速找出原因。
