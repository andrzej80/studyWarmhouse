using System.Security.Cryptography;
using System.Text;
using DevicesService.Data;
using DevicesService.Messaging;
using DevicesService.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DevicesService.Services;

public record NewDevice(Guid HomeId, Guid? RoomId, Guid TypeId, string Name, string? SerialNumber, string? Address);

/// <summary>Adds, changes and removes devices.</summary>
public class DeviceRegistry(IDeviceRepository devices, IOutbox outbox, DevicesDbContext db, IConfiguration config)
{
    public async Task<(Device Device, string? Key)> RegisterAsync(NewDevice request, CancellationToken ct)
    {
        ValidateName(request.Name);
        ValidateAddress(request.Address);

        var type = await devices.GetTypeAsync(request.TypeId, ct)
                   ?? throw new ApiException(422, "device_type_not_found", "Такого типа устройства нет");

        if (request.SerialNumber is not null)
        {
            var existing = await devices.FindBySerialNumberAsync(request.TypeId, request.SerialNumber, ct);
            if (existing is not null) return await RegisterAgainAsync(existing, request, ct);
        }

        var key = request.Address is null ? GenerateKey() : null;
        var device = new Device
        {
            Id = Guid.NewGuid(),
            TypeId = type.Id,
            Type = type,
            HomeId = request.HomeId,
            RoomId = request.RoomId,
            Name = request.Name,
            SerialNumber = request.SerialNumber,
            Address = request.Address,
            KeyHash = Hash(key),
            CreatedAt = DateTime.UtcNow
        };
        devices.Add(device);
        outbox.Add(MessageTypes.DeviceRegistered, device.Id, Settings(device));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw AlreadyExists();
        }

        return (device, key);
    }

    public async Task<Device> UpdateAsync(Guid id, Action<Device> change, CancellationToken ct)
    {
        var device = await devices.GetAsync(id, ct) ?? throw ApiException.DeviceNotFound();
        change(device);
        ValidateName(device.Name);
        ValidateAddress(device.Address);
        outbox.Add(MessageTypes.DeviceUpdated, device.Id, Settings(device));
        await db.SaveChangesAsync(ct);
        return device;
    }

    public async Task RemoveAsync(Guid id, CancellationToken ct)
    {
        var device = await devices.GetAsync(id, ct) ?? throw ApiException.DeviceNotFound();
        devices.Remove(device);
        outbox.Add(MessageTypes.DeviceRemoved, device.Id, new DeviceRemoved(device.Id, device.HomeId));
        await db.SaveChangesAsync(ct);
    }

    public static ConnectionSettings Settings(Device device) =>
        new(device.Id, device.HomeId, device.Type.Protocol, device.Address, device.KeyHash);

    // The key is stored only as a hash, so a lost key is replaced with a new one
    private async Task<(Device, string?)> RegisterAgainAsync(Device device, NewDevice request, CancellationToken ct)
    {
        var canReissueKey = device.Status == DeviceStatus.Pending && device.HomeId == request.HomeId
                            && device.Address is null && request.Address is null;
        if (!canReissueKey) throw AlreadyExists();

        var key = GenerateKey();
        device.Name = request.Name;
        device.RoomId = request.RoomId;
        device.KeyHash = Hash(key);
        outbox.Add(MessageTypes.DeviceUpdated, device.Id, Settings(device));
        await db.SaveChangesAsync(ct);
        return (device, key);
    }

    private static void ValidateName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw ApiException.BadRequest("Название не может быть пустым");
    }

    // The gateway calls this address, so only known hosts are allowed
    private void ValidateAddress(string? address)
    {
        if (address is null) return;

        var allowedHosts = (config["ALLOWED_DEVICE_HOSTS"] ?? "").Split(',', StringSplitOptions.TrimEntries);
        var valid = Uri.TryCreate(address, UriKind.Absolute, out var uri)
                    && uri.Scheme is "http" or "https"
                    && allowedHosts.Contains(uri!.Host);
        if (!valid) throw ApiException.BadRequest("Недопустимый адрес устройства");
    }

    private static ApiException AlreadyExists() =>
        new(409, "device_already_exists", "Устройство с таким серийным номером уже подключено");

    private static string GenerateKey() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    private static string? Hash(string? key) =>
        key is null ? null : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
}
