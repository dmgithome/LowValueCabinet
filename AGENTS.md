# AGENTS.md

本文件为 AI 代理在此仓库中工作时提供指导。

---

## 沟通风格（强制）

- 统一使用**普通人能看懂**的中文表达，避免堆术语；必须解释“这件事对业务意味着什么”。
- 默认按三段输出：`发生了什么` / `为什么会这样` / `准备怎么做`。
- 每次给结论时，必须附带关键证据，证据要写成可直接理解的内容，不只写概念名词。
- 说明协议或命令时，必须直接给出实际示例（如 topic、payload、接口路径）。
- 需要用户做选择时（包括 `request_user_input` 场景），必须先写清“为什么现在要选”，再给 2-3 个白话选项，并标注推荐项与推荐理由。
- 禁止把用户留在“看不懂但要拍板”的状态；若存在不确定性，先解释影响再提问。

---

## 项目概述

**LowValueCabinet** 是一个 .NET 8 ASP.NET Core MVC 应用，用于管理带 IoT 重量传感器的低值耗材货柜。项目采用 Clean Architecture 四层架构：

- **Domain**：实体、枚举、通用类型（无依赖）
- **Application**：接口、DTO、业务规则（依赖 Domain）
- **Infrastructure**：EF Core、MQTT、外部服务（依赖 Application）
- **Web**：控制器、视图、Program.cs（依赖 Infrastructure + Application）

### 重构来源

本项目是对 `/Users/dm/code/lvcabinetWeb` 老项目的重构。**MQTT 消息的解析逻辑必须完全参考老项目的实现**，确保协议兼容性。

修改 MQTT 相关代码时，务必先查阅老项目中的对应实现：
- 消息格式、字段定义
- 解析逻辑、字节序
- 设备指令的编码/解码方式

---

## 构建 / 运行 / 测试命令

```bash
# 还原依赖
dotnet restore

# 构建解决方案
dotnet build

# 运行 Web 应用
dotnet run --project LowValueCabinet.Web

# 运行所有测试
dotnet test

# 按名称运行单个测试
dotnet test --filter "FullyQualifiedName~QuantityChanged_UpdatesWeight"

# 运行指定测试类
dotnet test --filter "FullyQualifiedName~InventoryUpdateUseCaseTests"

# 详细输出
dotnet test --logger "console;verbosity=detailed"

# EF Core 迁移（在解决方案根目录执行）
dotnet ef migrations add <MigrationName> --project LowValueCabinet.Infrastructure --startup-project LowValueCabinet.Web
dotnet ef database update --project LowValueCabinet.Infrastructure --startup-project LowValueCabinet.Web
```

---

## 代码风格指南

### 通用约定

- **目标框架**：.NET 8.0
- **可空引用类型**：启用（`<Nullable>enable</Nullable>`）
- **隐式 Using**：启用（`<ImplicitUsings>enable</ImplicitUsings>`）
- **语言版本**：C# 12

### 命名约定

| 元素 | 约定 | 示例 |
|------|------|------|
| 类/接口 | PascalCase | `CabinetService`, `ICabinetService` |
| 方法 | PascalCase | `GetCabinetByIdAsync` |
| 属性 | PascalCase | `IsSuccess`, `ErrorMessage` |
| 私有字段 | _camelCase | `_context`, `_logger` |
| 参数 | camelCase | `cabinetGroupId`, `pageIndex` |
| 异步方法 | 以 `Async` 结尾 | `CreateCabinetAsync` |

### 文件组织

- **一个文件一个类**（相关的小类型如 `Result` 和 `Result<T>` 可放一起）
- **文件作用域命名空间**：使用 `namespace X.Y.Z;`（非块级风格）
- **实体按领域分组**：`Entities/Inventory/`、`Entities/Monitoring/` 等

### 导入顺序

```csharp
// 1. 项目命名空间（按字母排序）
using LowValueCabinet.Application.Common;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;

// 2. Microsoft/System 命名空间（按字母排序）
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
```

### 错误处理

- 业务操作使用 `Result` / `Result<T>` 模式（不抛异常）
- 使用结构化日志：`_logger.LogError(ex, "Message {Param}", value)`
- 捕获具体异常，禁止空 `catch {}`
- BackgroundService：主循环用 try-catch 包裹，记录日志后继续

```csharp
// ✅ 正确：Result 模式
public async Task<Result> UpdateCabinetAsync(Cabinet cabinet)
{
    var existing = await _context.Cabinets.FindAsync(cabinet.Id);
    if (existing == null)
        return Result.Failure("货柜不存在");
    // ...
    return Result.Success();
}

// ✅ 正确：结构化日志
_logger.LogInformation("创建货柜: {Name}", cabinet.Name);
_logger.LogWarning("同步失败: {Error}", result.ErrorMessage);
```

### 依赖注入

- **Scoped**：使用 DbContext 的服务（`ICabinetService`、`ISpdService`）
- **Singleton**：需要跨请求保持状态的服务（`IMqttService`、`IReplenishDetector`）
- **BackgroundService**：使用 `IServiceScopeFactory` 创建 Scoped DbContext

```csharp
// ✅ BackgroundService 模式
using var scope = _serviceProvider.CreateScope();
var service = scope.ServiceProvider.GetRequiredService<ISpdService>();
```

### Controller 模式

- 继承 `Controller`（MVC）而非 `ControllerBase`（API）
- POST 操作使用 `[ValidateAntiForgeryToken]`
- 成功返回 `View()`，实体不存在返回 `NotFound()`
- 使用 `TempData["Success"]` / `TempData["Error"]` 显示提示消息

### 实体模式

- 所有实体包含 `Id`（int）、`CreatedAt`、`UpdatedAt`
- 属性使用 XML 文档注释
- 集合初始化：`public virtual ICollection<X> Items { get; set; } = new List<X>();`
- 字符串属性默认 `string.Empty` 或使用 `?` 标记可空

---

## SQLite 最佳实践（重要）

### 连接管理

1. **每个异步操作独立管理 DbContext**（通过 DI Scoped 生命周期）
2. **使用完立即 Dispose**（Scoped DI 自动处理）
3. **禁止跨线程共享 DbContext**

### WAL 模式配置

```sql
PRAGMA journal_mode=WAL;
PRAGMA synchronous=NORMAL;
PRAGMA busy_timeout=30000;
PRAGMA foreign_keys=ON;
```

### 事务规则

```csharp
// ❌ 错误：长时间持有事务
using var transaction = await context.Database.BeginTransactionAsync();
await HeavyComputation(); // 持有锁！
await transaction.CommitAsync();

// ✅ 正确：先计算，再短事务
var result = await HeavyComputation();
using var transaction = await context.Database.BeginTransactionAsync();
try
{
    context.Items.Add(new Item { Data = result });
    await context.SaveChangesAsync();
    await transaction.CommitAsync();
}
catch
{
    await transaction.RollbackAsync();
    throw;
}
```

### 批量操作

```csharp
// ❌ 错误：循环中多次 SaveChanges
foreach (var item in items)
{
    context.Add(item);
    await context.SaveChangesAsync(); // 每次都获取写锁！
}

// ✅ 正确：批量提交
context.AddRange(items);
await context.SaveChangesAsync();
```

### 常见 SQLite 问题

1. **缺失索引**：为常用查询的外键添加索引
2. **N+1 查询**：使用 `.Include()` 或显式 JOIN
3. **类型混用**：日期用 UNIX 时间戳，布尔用 0/1
4. **写入并发**：即使启用 WAL，同一时间也只能有一个写事务

---

## 测试约定

- **框架**：xUnit，使用 `[Fact]` 特性
- **命名**：`方法名_场景_预期结果`
- **内存 SQLite**：使用 `Data Source=:memory:` 隔离测试
- **Fake 优于 Mock**：创建简单的接口假实现

```csharp
[Fact]
public async Task QuantityChanged_UpdatesWeight_WritesHistory_AndUpdatesMonitoring()
{
    using var context = CreateDbContext(out var connection);
    using var _ = connection;
    // Arrange, Act, Assert...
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
```

---

## 项目结构

```
LowValueCabinet/
├── LowValueCabinet.Domain/           # 实体、枚举、通用类型
│   ├── Common/                       # Result, PagedResult
│   ├── Entities/                     # 按领域分组
│   │   ├── Inventory/                # Cabinet, Weight, Goods
│   │   ├── Monitoring/               # MonitoringItem, Strategy
│   │   └── Apply/                    # ApplyOrder, ApplyItem
│   └── Enums/
├── LowValueCabinet.Application/      # 接口、DTO
│   ├── Interfaces/                   # 服务契约
│   └── Common/                       # 配置选项类
├── LowValueCabinet.Infrastructure/   # 实现
│   ├── Data/                         # AppDbContext
│   ├── Migrations/                   # EF Core 迁移
│   ├── Services/                     # 服务实现
│   └── Workers/                      # 后台服务
├── LowValueCabinet.Web/              # ASP.NET Core MVC
│   ├── Controllers/
│   ├── Views/
│   ├── Models/                       # 视图模型
│   └── Program.cs
└── LowValueCabinet.Tests/            # xUnit 测试
```

---

## 配置说明

配置使用 Options 模式。`appsettings.json` 主要配置节：

| 配置节 | 用途 |
|--------|------|
| `ConnectionStrings:DefaultConnection` | SQLite 数据库路径 |
| `Mqtt` | MQTT 代理设置 |
| `Spd` | 外部 SPD 系统集成 |
| `Jobs` | 后台任务执行间隔 |

---

## 提交前检查清单

- [ ] `dotnet build` 无错误通过
- [ ] `dotnet test` 全部通过
- [ ] 无类型抑制（禁止 `as any`、`@ts-ignore` 等效写法）
- [ ] DbContext 操作使用正确的作用域
- [ ] 异步方法以 `Async` 结尾
- [ ] 业务操作使用 Result 模式
- [ ] 日志使用结构化参数

---

## 快速失败（Fail-Fast）与反过度防御

1. **异常立即报错**。缺少必需数据或配置、状态异常时，明确指出原因。禁止用 `[]`、`{}`、`null` 或默认假值掩盖错误，例如把缺失的库存读数当作 `0`。预期的业务失败仍用 `Result.Failure(...)` 返回。
2. **缩小异常捕获范围**。禁止用大范围 `try/catch` 包裹业务流程。仅在网络、磁盘 I/O、外部 API、解析不可信输入等可能失败且能实际恢复或转换错误的边界捕获具体异常。捕获后必须处理、转换或重抛。后台服务也禁止只记日志或吞错后继续，恢复成功后才能继续本轮处理。
3. **入口只校验一次**。对 HTTP 请求、Webhook、环境变量等外部输入，在入口用守卫语句（guard clause）校验，不合法立即抛出明确异常。内部信任类型和调用契约，禁止冗余判空、层层使用 `?.` 或重复检查类型。
4. **只实现任务要求**。未经任务明确要求，禁止同时兼容新旧字段并相互回退、添加降级分支，或为一次性需求引入通用封装。

**后台服务的异常处理**。与第 113 行的 `BackgroundService` 规则冲突时，以本节为准。禁止用宽泛的 `try/catch` 包裹整个主循环，只记日志就静默进入下一轮。仅在单次 I/O、网络请求或外部依赖调用等明确可恢复或需要转换错误的边界捕获具体异常，并实际执行恢复、退避重试或错误转换。恢复失败或遇到不可恢复的异常时，必须向上传播异常或按服务契约显式终止服务。
