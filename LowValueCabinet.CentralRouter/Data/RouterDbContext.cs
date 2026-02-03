using LowValueCabinet.CentralRouter.Entities;
using Microsoft.EntityFrameworkCore;

namespace LowValueCabinet.CentralRouter.Data;

public class RouterDbContext : DbContext
{
    public RouterDbContext(DbContextOptions<RouterDbContext> options) : base(options)
    {
    }

    public DbSet<HostRoute> HostRoutes => Set<HostRoute>();
    public DbSet<SensorRoute> SensorRoutes => Set<SensorRoute>();
    public DbSet<CabinetRoute> CabinetRoutes => Set<CabinetRoute>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<HostRoute>(entity =>
        {
            entity.HasIndex(e => e.HostIp).IsUnique();
            entity.HasIndex(e => e.LastHeartbeatAt);
        });

        modelBuilder.Entity<SensorRoute>(entity =>
        {
            entity.HasIndex(e => e.SensorId).IsUnique();
            entity.HasIndex(e => e.OwnerHostIp);
            entity.HasIndex(e => e.ActualHostIp);
        });

        modelBuilder.Entity<CabinetRoute>(entity =>
        {
            entity.HasIndex(e => e.CabinetMac).IsUnique();
            entity.HasIndex(e => e.OwnerHostIp);
            entity.HasIndex(e => e.ActualHostIp);
        });
    }
}
