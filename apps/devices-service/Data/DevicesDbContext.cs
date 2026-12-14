using DevicesService.Legacy;
using DevicesService.Models;
using Microsoft.EntityFrameworkCore;

namespace DevicesService.Data;

public class DevicesDbContext(DbContextOptions<DevicesDbContext> options) : DbContext(options)
{
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<DeviceType> DeviceTypes => Set<DeviceType>();
    public DbSet<Command> Commands => Set<Command>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();
    public DbSet<LegacySensor> LegacySensors => Set<LegacySensor>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        builder.Properties<DeviceStatus>().HaveConversion<string>();
        builder.Properties<CapabilityKind>().HaveConversion<string>();
        builder.Properties<CommandSource>().HaveConversion<string>();
        builder.Properties<CommandStatus>().HaveConversion<string>();
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<DeviceType>(type =>
        {
            type.ToTable("device_types");
            type.HasMany(t => t.Capabilities).WithOne().HasForeignKey(c => c.DeviceTypeId);
            type.Navigation(t => t.Capabilities).AutoInclude();
            type.HasData(SeedData.DeviceTypes);
        });

        builder.Entity<Capability>(capability =>
        {
            capability.ToTable("capabilities");
            capability.HasIndex(c => new { c.DeviceTypeId, c.Code }).IsUnique();
            capability.HasData(SeedData.Capabilities);
        });

        builder.Entity<Device>(device =>
        {
            device.ToTable("devices");
            device.Property(d => d.Id).ValueGeneratedNever();
            device.HasOne(d => d.Type).WithMany().HasForeignKey(d => d.TypeId);
            device.HasMany(d => d.States).WithOne().HasForeignKey(s => s.DeviceId);
            device.Navigation(d => d.Type).AutoInclude();
            device.Navigation(d => d.States).AutoInclude();
            device.HasIndex(d => d.HomeId);
            device.HasIndex(d => new { d.TypeId, d.SerialNumber }).IsUnique();
        });

        builder.Entity<DeviceState>(state =>
        {
            state.ToTable("device_states");
            state.HasKey(s => new { s.DeviceId, s.CapabilityId });
            state.HasOne(s => s.Capability).WithMany().HasForeignKey(s => s.CapabilityId);
            state.Navigation(s => s.Capability).AutoInclude();
        });

        builder.Entity<Command>(command =>
        {
            command.ToTable("commands");
            command.Property(c => c.Id).ValueGeneratedNever();
            command.HasOne<Device>().WithMany().HasForeignKey(c => c.DeviceId);
            command.HasOne(c => c.Capability).WithMany().HasForeignKey(c => c.CapabilityId);
            command.Navigation(c => c.Capability).AutoInclude();
            command.HasIndex(c => c.RequestId).IsUnique();
        });

        builder.Entity<OutboxMessage>(message =>
        {
            message.ToTable("outbox_messages");
            message.Property(m => m.Id).ValueGeneratedNever();
            message.Property(m => m.Payload).HasColumnType("jsonb");
            message.HasIndex(m => m.CreatedAt).HasFilter("\"SentAt\" IS NULL");
        });

        builder.Entity<LegacySensor>(sensor =>
        {
            sensor.ToTable("legacy_sensors");
            sensor.HasKey(s => s.SensorId);
            sensor.Property(s => s.SensorId).ValueGeneratedNever();
        });
    }
}
