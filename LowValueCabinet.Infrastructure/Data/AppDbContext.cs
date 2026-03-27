using LowValueCabinet.Domain.Entities.Apply;
using LowValueCabinet.Domain.Entities.Device;
using LowValueCabinet.Domain.Entities.Integration;
using LowValueCabinet.Domain.Entities.Inventory;
using LowValueCabinet.Domain.Entities.Monitoring;
using LowValueCabinet.Domain.Entities.Settings;
using Microsoft.EntityFrameworkCore;

namespace LowValueCabinet.Infrastructure.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    // Inventory
    public DbSet<Goods> Goods => Set<Goods>();
    public DbSet<GoodsUnitWeight> GoodsUnitWeights => Set<GoodsUnitWeight>();
    public DbSet<CabinetGroup> CabinetGroups => Set<CabinetGroup>();
    public DbSet<Cabinet> Cabinets => Set<Cabinet>();
    public DbSet<Weight> Weights => Set<Weight>();
    public DbSet<RecordWeightGoodsNum> RecordWeightGoodsNums => Set<RecordWeightGoodsNum>();
    public DbSet<RepositoryTree> RepositoryTrees => Set<RepositoryTree>();

    // Monitoring
    public DbSet<MonitoringItem> MonitoringItems => Set<MonitoringItem>();
    public DbSet<MonitoringStrategy> MonitoringStrategies => Set<MonitoringStrategy>();
    public DbSet<MonitoringStateLog> MonitoringStateLogs => Set<MonitoringStateLog>();

    // Apply
    public DbSet<ApplyOrder> ApplyOrders => Set<ApplyOrder>();
    public DbSet<ApplyItem> ApplyItems => Set<ApplyItem>();
    public DbSet<ApplyOrderFail> ApplyOrderFails => Set<ApplyOrderFail>();
    public DbSet<ApplyItemFail> ApplyItemFails => Set<ApplyItemFail>();

    // Device
    public DbSet<NeighborHost> NeighborHosts => Set<NeighborHost>();
    public DbSet<NeighborSensor> NeighborSensors => Set<NeighborSensor>();
    public DbSet<SendedMacAndIp> SendedMacAndIps => Set<SendedMacAndIp>();

    // Integration
    public DbSet<UpdateCursor> UpdateCursors => Set<UpdateCursor>();
    public DbSet<IntegrationEndpoint> IntegrationEndpoints => Set<IntegrationEndpoint>();

    // Settings
    public DbSet<SystemConfig> SystemConfigs => Set<SystemConfig>();
    public DbSet<SetBackLight> SetBackLights => Set<SetBackLight>();
    public DbSet<SetSPDSyncTimeInterval> SetSpdSyncTimeIntervals => Set<SetSPDSyncTimeInterval>();
    public DbSet<SetAutoApplication> SetAutoApplications => Set<SetAutoApplication>();
    public DbSet<MqttSettings> MqttSettings => Set<MqttSettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ========================================
        // Inventory 配置
        // ========================================

        // Goods
        modelBuilder.Entity<Goods>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.SubCode).IsUnique();
            entity.Property(e => e.SubCode).HasMaxLength(100).IsRequired();
            entity.Property(e => e.Name).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Spec).HasMaxLength(200);
            entity.Property(e => e.Brand).HasMaxLength(100);
            entity.Property(e => e.Unit).HasMaxLength(50);
            entity.Property(e => e.Supplier).HasMaxLength(200);
            entity.Property(e => e.Manufacturer).HasMaxLength(200);
            entity.Property(e => e.MainCode).HasMaxLength(100);
            entity.Property(e => e.UnitWeight).HasPrecision(18, 4);
        });

        // GoodsUnitWeight
        modelBuilder.Entity<GoodsUnitWeight>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.SubCode);
            entity.Property(e => e.SubCode).HasMaxLength(100).IsRequired();
            entity.Property(e => e.UnitWeight).HasPrecision(18, 4);
        });

        // CabinetGroup
        modelBuilder.Entity<CabinetGroup>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(100).IsRequired();
            entity.Property(e => e.Code).HasMaxLength(50);
            entity.Property(e => e.BindRepName).HasMaxLength(100);
            entity.Property(e => e.Location).HasMaxLength(200);
            entity.Property(e => e.DepName).HasMaxLength(100);
            entity.Property(e => e.DepLocation).HasMaxLength(200);
        });

        // Cabinet
        modelBuilder.Entity<Cabinet>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.CabinetGroupId);
            entity.Property(e => e.Name).HasMaxLength(100).IsRequired();
            entity.Property(e => e.SdCode).HasMaxLength(100);
            entity.Property(e => e.SdIp).HasMaxLength(50);
            entity.Property(e => e.Desc).HasMaxLength(50);
            entity.Property(e => e.BroadcastMac).HasMaxLength(50);

            entity.HasOne(e => e.CabinetGroup)
                  .WithMany(g => g.Cabinets)
                  .HasForeignKey(e => e.CabinetGroupId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // Weight
        modelBuilder.Entity<Weight>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.CabinetId);
            entity.HasIndex(e => e.SensorId).IsUnique();
            entity.HasIndex(e => new { e.CabinetId, e.SubCode });
            entity.Property(e => e.Name).HasMaxLength(100).IsRequired();
            entity.Property(e => e.SensorId).HasMaxLength(100).UseCollation("NOCASE");
            entity.Property(e => e.SubCode).HasMaxLength(100);
            entity.Property(e => e.Desc).HasMaxLength(50);
            entity.Property(e => e.Offset).HasPrecision(18, 4);
            entity.Property(e => e.Scale).HasPrecision(18, 4);
            entity.Property(e => e.UnitWeight).HasPrecision(18, 4);
            entity.Property(e => e.TotalWeight).HasPrecision(18, 4);

            entity.HasOne(e => e.Cabinet)
                  .WithMany(c => c.Weights)
                  .HasForeignKey(e => e.CabinetId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // RecordWeightGoodsNum
        modelBuilder.Entity<RecordWeightGoodsNum>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.SubCode);
            entity.HasIndex(e => e.RecordTime);
            entity.Property(e => e.CabinetName).HasMaxLength(100);
            entity.Property(e => e.WeightName).HasMaxLength(100);
            entity.Property(e => e.SubCode).HasMaxLength(100);
            entity.Property(e => e.GoodsName).HasMaxLength(200);
            entity.Property(e => e.Specification).HasMaxLength(200);
            entity.Property(e => e.Manufacturer).HasMaxLength(200);
            entity.Property(e => e.SensorId).HasMaxLength(100);
        });

        // RepositoryTree
        modelBuilder.Entity<RepositoryTree>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.RpId);
            entity.Property(e => e.Code).HasMaxLength(50);
            entity.Property(e => e.Name).HasMaxLength(100);
        });

        // ========================================
        // Monitoring 配置
        // ========================================

        // MonitoringItem
        modelBuilder.Entity<MonitoringItem>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.CabinetGroupId, e.SubCode }).IsUnique();
            entity.HasIndex(e => e.LifecycleState);
            entity.HasIndex(e => e.IsInPool);
            entity.Property(e => e.SubCode).HasMaxLength(100).IsRequired();
        });

        // MonitoringStrategy
        modelBuilder.Entity<MonitoringStrategy>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.CabinetGroupId, e.SubCode }).IsUnique();
            entity.Property(e => e.SubCode).HasMaxLength(100).IsRequired();
            entity.Property(e => e.FixedApplyQuantity).HasDefaultValue(0);
            entity.Property(e => e.TargetStockQuantity).HasDefaultValue(0);
        });

        // MonitoringStateLog
        modelBuilder.Entity<MonitoringStateLog>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.MonitoringItemId);
            entity.HasIndex(e => e.OccurredAt);
            entity.Property(e => e.Reason).HasMaxLength(200);
            entity.Property(e => e.Operator).HasMaxLength(100);

            entity.HasOne(e => e.MonitoringItem)
                  .WithMany(m => m.StateLogs)
                  .HasForeignKey(e => e.MonitoringItemId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ========================================
        // Apply 配置
        // ========================================

        // ApplyOrder
        modelBuilder.Entity<ApplyOrder>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Code);
            entity.HasIndex(e => e.CabinetGroupId);
            entity.HasIndex(e => e.State);
            entity.HasIndex(e => e.CreatedAt);
            entity.Property(e => e.Code).HasMaxLength(50).IsRequired();
            entity.Property(e => e.Comment).HasMaxLength(500);
            entity.Property(e => e.SpdOrderId).HasMaxLength(100);
            entity.Property(e => e.FailReason).HasMaxLength(500);
        });

        // ApplyItem
        modelBuilder.Entity<ApplyItem>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.ApplyOrderId);
            entity.HasIndex(e => e.SubCode);
            entity.Property(e => e.SubCode).HasMaxLength(100).IsRequired();
            entity.Property(e => e.GoodsName).HasMaxLength(200);
            entity.Property(e => e.Location).HasMaxLength(200);

            entity.HasOne(e => e.ApplyOrder)
                  .WithMany(o => o.Items)
                  .HasForeignKey(e => e.ApplyOrderId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ApplyOrderFail
        modelBuilder.Entity<ApplyOrderFail>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.CreatedAt);
            entity.Property(e => e.Code).HasMaxLength(50).IsRequired();
            entity.Property(e => e.Comment).HasMaxLength(500);
            entity.Property(e => e.FailReason).HasMaxLength(500);
        });

        // ApplyItemFail
        modelBuilder.Entity<ApplyItemFail>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.ApplyOrderFailId);
            entity.Property(e => e.SubCode).HasMaxLength(100).IsRequired();
            entity.Property(e => e.GoodsName).HasMaxLength(200);
            entity.Property(e => e.FailReason).HasMaxLength(500);

            entity.HasOne(e => e.ApplyOrderFail)
                  .WithMany(o => o.Items)
                  .HasForeignKey(e => e.ApplyOrderFailId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ========================================
        // Device 配置
        // ========================================

        modelBuilder.Entity<NeighborHost>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Ip).HasMaxLength(50);
            entity.Property(e => e.Mac).HasMaxLength(50);
            entity.Property(e => e.HostName).HasMaxLength(100);
        });

        modelBuilder.Entity<NeighborSensor>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.SensorId).HasMaxLength(100);
            entity.Property(e => e.CabinetMac).HasMaxLength(50);
        });

        modelBuilder.Entity<SendedMacAndIp>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Mac).HasMaxLength(50);
            entity.Property(e => e.Ip).HasMaxLength(50);
        });

        // ========================================
        // Integration 配置
        // ========================================

        modelBuilder.Entity<UpdateCursor>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Name).IsUnique();
            entity.Property(e => e.Name).HasMaxLength(50).IsRequired();
        });

        modelBuilder.Entity<IntegrationEndpoint>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Name).IsUnique();
            entity.Property(e => e.Name).HasMaxLength(100).IsRequired();
            entity.Property(e => e.Url).HasMaxLength(500);
            entity.Property(e => e.Type).HasMaxLength(50);
            entity.Property(e => e.Description).HasMaxLength(500);
        });

        // ========================================
        // Settings 配置
        // ========================================

        modelBuilder.Entity<SystemConfig>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Key).IsUnique();
            entity.Property(e => e.Key).HasMaxLength(100).IsRequired();
            entity.Property(e => e.StringValue).HasMaxLength(500);
            entity.Property(e => e.Description).HasMaxLength(500);
            entity.Property(e => e.NumberValue).HasPrecision(18, 4);
        });

        modelBuilder.Entity<SetBackLight>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.StartTime).HasMaxLength(10);
            entity.Property(e => e.EndTime).HasMaxLength(10);
        });

        modelBuilder.Entity<SetSPDSyncTimeInterval>(entity =>
        {
            entity.HasKey(e => e.Id);
        });

        modelBuilder.Entity<SetAutoApplication>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ExecuteTimePoints).HasMaxLength(200);
            entity.Property(e => e.ExecuteWeekDays).HasMaxLength(50);
            entity.Property(e => e.GlobalWarningEnabled).HasDefaultValue(true);
            entity.Property(e => e.BlockRetriggerUntilReplenished).HasDefaultValue(true);
        });

        modelBuilder.Entity<MqttSettings>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.LocalUsername).HasMaxLength(100);
            entity.Property(e => e.LocalPassword).HasMaxLength(200);
            entity.Property(e => e.CentralHost).HasMaxLength(200);
            entity.Property(e => e.CentralUsername).HasMaxLength(100);
            entity.Property(e => e.CentralPassword).HasMaxLength(200);
            entity.Property(e => e.LocalHostIp).HasMaxLength(50);
            entity.Property(e => e.LocalHostName).HasMaxLength(100);
            entity.Property(e => e.RegisterApiUrl).HasMaxLength(500);
            entity.Property(e => e.SyncApiUrl).HasMaxLength(500);
            entity.Property(e => e.ApiKey).HasMaxLength(200);
        });
    }
}
