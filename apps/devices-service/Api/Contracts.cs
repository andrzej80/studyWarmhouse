using DevicesService.Models;

namespace DevicesService.Api;

public record ErrorResponse(string Code, string Message);

public record ItemsResponse<T>(IEnumerable<T> Items);

public record CapabilityResponse(string Code, CapabilityKind Kind, string? Unit, string[]? AllowedValues);

public record DeviceTypeResponse(Guid Id, string Name, string Manufacturer, string Protocol, IEnumerable<CapabilityResponse> Capabilities)
{
    public static DeviceTypeResponse From(DeviceType t) => new(t.Id, t.Name, t.Manufacturer, t.Protocol,
        t.Capabilities.Select(c => new CapabilityResponse(c.Code, c.Kind, c.Unit, c.AllowedValues)));
}

public record DeviceStateResponse(string Capability, string Value, DateTime UpdatedAt)
{
    public static IEnumerable<DeviceStateResponse> From(Device device) =>
        device.States.Select(s => new DeviceStateResponse(s.Capability.Code, s.Value, s.UpdatedAt));
}

public record DeviceSummaryResponse(Guid Id, Guid TypeId, Guid? RoomId, string Name, DeviceStatus Status,
    IEnumerable<DeviceStateResponse> States)
{
    public static DeviceSummaryResponse From(Device d) =>
        new(d.Id, d.TypeId, d.RoomId, d.Name, d.Status, DeviceStateResponse.From(d));
}

public record DeviceResponse(Guid Id, Guid HomeId, Guid? RoomId, string Name, string? SerialNumber, string? Address,
    DeviceStatus Status, DeviceTypeResponse Type, IEnumerable<DeviceStateResponse> States, DateTime CreatedAt)
{
    public static DeviceResponse From(Device d) => new(d.Id, d.HomeId, d.RoomId, d.Name, d.SerialNumber, d.Address,
        d.Status, DeviceTypeResponse.From(d.Type), DeviceStateResponse.From(d), d.CreatedAt);
}

public record CreateDeviceRequest(Guid? HomeId, Guid? RoomId, Guid? TypeId, string? Name, string? SerialNumber, string? Address);

public record CreatedDeviceResponse(DeviceResponse Device, string? DeviceKey);

public record CreateCommandRequest(Guid? RequestId, string? Capability, string? Value);

public record CommandResponse(Guid Id, Guid RequestId, Guid DeviceId, string Capability, string Value,
    CommandSource Source, CommandStatus Status, string? Error, DateTime CreatedAt, DateTime ExpiresAt)
{
    public static CommandResponse From(Command c) => new(c.Id, c.RequestId, c.DeviceId, c.Capability.Code, c.Value,
        c.Source, c.Status, c.Error, c.CreatedAt, c.ExpiresAt);
}
