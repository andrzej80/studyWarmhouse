using System.Text.Json;

namespace DevicesService.Messaging;

public static class Topics
{
    public const string DeviceCommands = "device-commands";
    public const string DeviceReports = "device-reports";
    public const string DeviceEvents = "device-events";

    public static string ForMessage(string type) =>
        type == MessageTypes.CommandRequested ? DeviceCommands : DeviceEvents;
}

public static class MessageTypes
{
    public const string CommandRequested = "device.command.requested";
    public const string CommandCompleted = "device.command.completed";
    public const string CommandFailed = "device.command.failed";
    public const string StateReported = "device.state.reported";
    public const string StateChanged = "device.state.changed";
    public const string DeviceRegistered = "device.registered";
    public const string DeviceUpdated = "device.updated";
    public const string DeviceRemoved = "device.removed";
}

public record Envelope<T>(Guid MessageId, string Type, DateTime OccurredAt, T Data);

public record ConnectionSettings(Guid DeviceId, Guid HomeId, string Protocol, string? Address, string? KeyHash);

public record DeviceRemoved(Guid DeviceId, Guid HomeId);

public record CommandRequested(Guid CommandId, Guid DeviceId, string Capability, string Value, DateTime ExpiresAt);

public record CommandCompleted(Guid CommandId, Guid DeviceId);

public record CommandFailed(Guid CommandId, Guid DeviceId, string Reason);

public record StateValue(string Capability, string Value);

public record StateReported(Guid DeviceId, string Status, List<StateValue> States);

public record StateChanged(Guid DeviceId, Guid HomeId, string Status, List<StateValue> States);

public static class MessageJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}
