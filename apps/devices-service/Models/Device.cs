namespace DevicesService.Models;

public class Device
{
    public Guid Id { get; init; }
    public Guid TypeId { get; init; }
    public DeviceType Type { get; init; } = null!;
    public Guid HomeId { get; init; }
    public Guid? RoomId { get; set; }
    public required string Name { get; set; }
    public string? SerialNumber { get; init; }
    public string? Address { get; set; }
    public string? KeyHash { get; set; }
    public DeviceStatus Status { get; private set; } = DeviceStatus.Pending;
    public DateTime CreatedAt { get; init; }
    public List<DeviceState> States { get; } = [];

    public Capability? FindCapability(string code) => Type.Capabilities.Find(c => c.Code == code);

    /// <summary>Returns true if the status has changed.</summary>
    public bool ApplyStatus(DeviceStatus status)
    {
        if (Status == status) return false;
        Status = status;
        return true;
    }

    /// <summary>Returns true if the value has changed. Outdated and unknown states are ignored.</summary>
    public bool ApplyState(string capabilityCode, string value, DateTime at)
    {
        var capability = FindCapability(capabilityCode);
        if (capability is null || !capability.Accepts(value)) return false;

        var state = States.Find(s => s.CapabilityId == capability.Id);
        if (state is null)
        {
            States.Add(new DeviceState { DeviceId = Id, CapabilityId = capability.Id, Value = value, UpdatedAt = at });
            return true;
        }

        if (state.UpdatedAt >= at) return false;

        var changed = state.Value != value;
        state.Value = value;
        state.UpdatedAt = at;
        return changed;
    }
}

public class DeviceState
{
    public Guid DeviceId { get; init; }
    public Guid CapabilityId { get; init; }
    public Capability Capability { get; init; } = null!;
    public required string Value { get; set; }
    public DateTime UpdatedAt { get; set; }
}
