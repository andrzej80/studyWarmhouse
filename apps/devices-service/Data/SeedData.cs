using DevicesService.Models;

namespace DevicesService.Data;

public static class SeedData
{
    public static readonly Guid HeatingRelayId = Guid.Parse("9a0b1c2d-3e4f-4a5b-8c6d-7e8f9a0b1c2d");
    public static readonly Guid TemperatureSensorId = Guid.Parse("1f2e3d4c-5b6a-4978-8796-a5b4c3d2e1f0");
    public static readonly Guid GateLockId = Guid.Parse("4c5d6e7f-8091-4a2b-b3c4-d5e6f7081920");

    public static readonly DeviceType[] DeviceTypes =
    [
        new() { Id = HeatingRelayId, Name = "Реле отопления", Manufacturer = "Partner One", Protocol = "mqtt" },
        new() { Id = TemperatureSensorId, Name = "Датчик температуры", Manufacturer = "Partner Two", Protocol = "http" },
        new() { Id = GateLockId, Name = "Замок ворот", Manufacturer = "Partner One", Protocol = "mqtt" }
    ];

    public static readonly Capability[] Capabilities =
    [
        new()
        {
            Id = Guid.Parse("b1a2c3d4-0001-4000-8000-000000000001"), DeviceTypeId = HeatingRelayId,
            Code = "switch", Kind = CapabilityKind.Control, AllowedValues = ["on", "off"]
        },
        new()
        {
            Id = Guid.Parse("b1a2c3d4-0001-4000-8000-000000000002"), DeviceTypeId = TemperatureSensorId,
            Code = "temperature", Kind = CapabilityKind.Measure, Unit = "°C"
        },
        new()
        {
            Id = Guid.Parse("b1a2c3d4-0001-4000-8000-000000000003"), DeviceTypeId = GateLockId,
            Code = "lock", Kind = CapabilityKind.Control, AllowedValues = ["locked", "unlocked"]
        }
    ];
}
