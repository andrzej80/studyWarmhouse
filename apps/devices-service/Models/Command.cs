namespace DevicesService.Models;

public class Command
{
    public Guid Id { get; init; }
    public Guid RequestId { get; init; }
    public Guid DeviceId { get; init; }
    public Guid CapabilityId { get; init; }
    public Capability Capability { get; init; } = null!;
    public required string Value { get; init; }
    public CommandSource Source { get; init; }
    public Guid InitiatorId { get; init; }
    public CommandStatus Status { get; private set; } = CommandStatus.Requested;
    public string? Error { get; private set; }
    public DateTime CreatedAt { get; init; }
    public DateTime ExpiresAt { get; init; }

    public void Complete()
    {
        if (Status == CommandStatus.Requested) Status = CommandStatus.Completed;
    }

    public void Fail(string reason)
    {
        if (Status != CommandStatus.Requested) return;
        Status = CommandStatus.Failed;
        Error = reason;
    }
}
