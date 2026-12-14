using DevicesService.Data;
using DevicesService.Services;
using Microsoft.EntityFrameworkCore;

namespace DevicesService.Legacy;

/// <summary>
/// Copies monolith sensors to the device registry while both systems work together.
/// Uses only the public API of the monolith.
/// </summary>
public class MonolithSync(IServiceScopeFactory scopes, IHttpClientFactory clients, IConfiguration config, ILogger<MonolithSync> logger)
    : BackgroundService
{
    public const string HttpClientName = "monolith";

    private record Sensor(int Id, string Name, string Type);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(config.GetValue("MONOLITH_SYNC_SECONDS", 15)));
        do
        {
            try
            {
                await SyncAsync(ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("Monolith sync failed: {Reason}", e.Message);
            }
        } while (await timer.WaitForNextTickAsync(ct));
    }

    private async Task SyncAsync(CancellationToken ct)
    {
        // The monolith returns null instead of an empty list
        var sensors = await clients.CreateClient(HttpClientName).GetFromJsonAsync<List<Sensor>>("/api/v1/sensors", ct) ?? [];
        var temperatureSensors = sensors.Where(s => s.Type == "temperature")
            .Select(s => string.IsNullOrWhiteSpace(s.Name) ? s with { Name = $"Датчик {s.Id}" } : s)
            .ToDictionary(s => s.Id);

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<DevicesDbContext>();
        var registry = scope.ServiceProvider.GetRequiredService<DeviceRegistry>();
        var links = await db.LegacySensors.ToDictionaryAsync(l => l.SensorId, ct);

        // A link and its device are always saved together
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        foreach (var sensor in temperatureSensors.Values)
        {
            if (!links.TryGetValue(sensor.Id, out var link))
                await ImportAsync(sensor, db, registry, ct);
            else if (link.Name != sensor.Name)
                await RenameAsync(sensor, link, db, registry, ct);
        }

        foreach (var link in links.Values.Where(l => !temperatureSensors.ContainsKey(l.SensorId)))
            await RemoveAsync(link, db, registry, ct);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private async Task ImportAsync(Sensor sensor, DevicesDbContext db, DeviceRegistry registry, CancellationToken ct)
    {
        var (device, _) = await registry.RegisterAsync(new NewDevice(
            HomeId: config.GetValue<Guid>("LEGACY_HOME_ID"),
            RoomId: null,
            TypeId: SeedData.TemperatureSensorId,
            Name: sensor.Name,
            SerialNumber: null,
            Address: $"{config["TEMPERATURE_API_URL"]}/temperature/{sensor.Id}"), ct);
        db.LegacySensors.Add(new LegacySensor { SensorId = sensor.Id, DeviceId = device.Id, Name = sensor.Name });
        logger.LogInformation("Importing monolith sensor {SensorId} as device {DeviceId}", sensor.Id, device.Id);
    }

    // The device could already be removed through the new API, then only the link is changed
    private static async Task RenameAsync(Sensor sensor, LegacySensor link, DevicesDbContext db, DeviceRegistry registry, CancellationToken ct)
    {
        link.Name = sensor.Name;
        if (await db.Devices.AnyAsync(d => d.Id == link.DeviceId, ct))
            await registry.UpdateAsync(link.DeviceId, d => d.Name = sensor.Name, ct);
    }

    private static async Task RemoveAsync(LegacySensor link, DevicesDbContext db, DeviceRegistry registry, CancellationToken ct)
    {
        db.LegacySensors.Remove(link);
        if (await db.Devices.AnyAsync(d => d.Id == link.DeviceId, ct))
            await registry.RemoveAsync(link.DeviceId, ct);
    }
}
