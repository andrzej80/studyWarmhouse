namespace DevicesService.Legacy;

/// <summary>Links a monolith sensor to a device. The table is dropped together with the monolith.</summary>
public class LegacySensor
{
    public int SensorId { get; init; }
    public Guid DeviceId { get; init; }
    public required string Name { get; set; }
}
