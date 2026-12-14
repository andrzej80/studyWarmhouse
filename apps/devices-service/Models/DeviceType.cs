namespace DevicesService.Models;

public class DeviceType
{
    public Guid Id { get; init; }
    public required string Name { get; init; }
    public required string Manufacturer { get; init; }
    public required string Protocol { get; init; }
    public List<Capability> Capabilities { get; init; } = [];
}

public class Capability
{
    public Guid Id { get; init; }
    public Guid DeviceTypeId { get; init; }
    public required string Code { get; init; }
    public CapabilityKind Kind { get; init; }
    public string? Unit { get; init; }
    public string[]? AllowedValues { get; init; }

    public bool Accepts(string value) =>
        Kind == CapabilityKind.Control && (AllowedValues is null || AllowedValues.Contains(value));
}
