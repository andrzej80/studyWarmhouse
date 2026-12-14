using DevicesService.Data;
using DevicesService.Messaging;
using DevicesService.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DevicesService.Services;

public record CommandRequest(Guid RequestId, Guid DeviceId, string Capability, string Value, CommandSource Source, Guid InitiatorId);

/// <summary>Checks a command and saves it together with the message for the device gateway.</summary>
public class CommandHandler(IDeviceRepository devices, ICommandRepository commands, IOutbox outbox, DevicesDbContext db)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);

    public async Task<Command> HandleAsync(CommandRequest request, CancellationToken ct)
    {
        var device = await devices.GetAsync(request.DeviceId, ct) ?? throw ApiException.DeviceNotFound();

        var existing = await commands.FindByRequestIdAsync(request.RequestId, ct);
        if (existing is not null) return SameOrConflict(existing, request);

        var capability = device.FindCapability(request.Capability);
        if (capability is not { Kind: CapabilityKind.Control })
            throw new ApiException(422, "capability_not_supported", $"Устройство не поддерживает команду {request.Capability}");
        if (!capability.Accepts(request.Value))
            throw new ApiException(422, "value_not_allowed",
                $"Для {capability.Code} допустимы значения: {string.Join(", ", capability.AllowedValues ?? [])}");

        var now = DateTime.UtcNow;
        var command = new Command
        {
            Id = Guid.NewGuid(),
            RequestId = request.RequestId,
            DeviceId = device.Id,
            CapabilityId = capability.Id,
            Capability = capability,
            Value = request.Value,
            Source = request.Source,
            InitiatorId = request.InitiatorId,
            CreatedAt = now,
            ExpiresAt = now + Lifetime
        };
        commands.Add(command);
        outbox.Add(MessageTypes.CommandRequested, device.Id,
            new CommandRequested(command.Id, device.Id, capability.Code, command.Value, command.ExpiresAt));

        try
        {
            await db.SaveChangesAsync(ct);
            return command;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // The same request was saved by a parallel call
            db.ChangeTracker.Clear();
            var saved = await commands.FindByRequestIdAsync(request.RequestId, ct);
            if (saved is null) throw;
            return SameOrConflict(saved, request);
        }
    }

    private static Command SameOrConflict(Command command, CommandRequest request)
    {
        var same = command.DeviceId == request.DeviceId
                   && command.Capability.Code == request.Capability
                   && command.Value == request.Value;
        return same
            ? command
            : throw new ApiException(409, "request_id_conflict", "requestId уже использован для другой команды");
    }
}
