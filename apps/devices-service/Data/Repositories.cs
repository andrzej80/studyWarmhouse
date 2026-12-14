using DevicesService.Models;
using Microsoft.EntityFrameworkCore;

namespace DevicesService.Data;

public interface IDeviceRepository
{
    Task<Device?> GetAsync(Guid id, CancellationToken ct = default);
    Task<Device?> FindBySerialNumberAsync(Guid typeId, string serialNumber, CancellationToken ct = default);
    Task<List<Device>> ListByHomeAsync(Guid homeId, CancellationToken ct = default);
    Task<List<Device>> ListAllAsync(CancellationToken ct = default);
    Task<DeviceType?> GetTypeAsync(Guid id, CancellationToken ct = default);
    Task<List<DeviceType>> ListTypesAsync(CancellationToken ct = default);
    void Add(Device device);
    void Remove(Device device);
}

public interface ICommandRepository
{
    Task<Command?> GetAsync(Guid id, CancellationToken ct = default);
    Task<Command?> FindByRequestIdAsync(Guid requestId, CancellationToken ct = default);
    void Add(Command command);
}

public class DeviceRepository(DevicesDbContext db) : IDeviceRepository
{
    public Task<Device?> GetAsync(Guid id, CancellationToken ct) =>
        db.Devices.SingleOrDefaultAsync(d => d.Id == id, ct);

    public Task<Device?> FindBySerialNumberAsync(Guid typeId, string serialNumber, CancellationToken ct) =>
        db.Devices.SingleOrDefaultAsync(d => d.TypeId == typeId && d.SerialNumber == serialNumber, ct);

    public Task<List<Device>> ListByHomeAsync(Guid homeId, CancellationToken ct) =>
        db.Devices.AsNoTracking().Where(d => d.HomeId == homeId).OrderBy(d => d.CreatedAt).ToListAsync(ct);

    public Task<List<Device>> ListAllAsync(CancellationToken ct) =>
        db.Devices.AsNoTracking().ToListAsync(ct);

    public Task<DeviceType?> GetTypeAsync(Guid id, CancellationToken ct) =>
        db.DeviceTypes.SingleOrDefaultAsync(t => t.Id == id, ct);

    public Task<List<DeviceType>> ListTypesAsync(CancellationToken ct) =>
        db.DeviceTypes.AsNoTracking().OrderBy(t => t.Name).ToListAsync(ct);

    public void Add(Device device) => db.Devices.Add(device);

    public void Remove(Device device) => db.Devices.Remove(device);
}

public class CommandRepository(DevicesDbContext db) : ICommandRepository
{
    public Task<Command?> GetAsync(Guid id, CancellationToken ct) =>
        db.Commands.SingleOrDefaultAsync(c => c.Id == id, ct);

    public Task<Command?> FindByRequestIdAsync(Guid requestId, CancellationToken ct) =>
        db.Commands.SingleOrDefaultAsync(c => c.RequestId == requestId, ct);

    public void Add(Command command) => db.Commands.Add(command);
}
