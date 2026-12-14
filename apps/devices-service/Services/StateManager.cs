using DevicesService.Data;
using DevicesService.Messaging;
using DevicesService.Models;

namespace DevicesService.Services;

/// <summary>Updates device states and command statuses. Publishes an event only if something has changed.</summary>
public class StateManager(IDeviceRepository devices, ICommandRepository commands, IOutbox outbox, DevicesDbContext db)
{
    public async Task OnStateReportedAsync(StateReported message, DateTime at)
    {
        var device = await devices.GetAsync(message.DeviceId);
        if (device is null) return;

        var status = message.Status == "online" ? DeviceStatus.Online : DeviceStatus.Offline;
        var statusChanged = device.ApplyStatus(status);
        var changedStates = message.States.Where(s => device.ApplyState(s.Capability, s.Value, at)).ToList();

        if (statusChanged || changedStates.Count > 0)
            outbox.Add(MessageTypes.StateChanged, device.Id,
                new StateChanged(device.Id, device.HomeId, message.Status, changedStates));

        await db.SaveChangesAsync();
    }

    public async Task OnCommandCompletedAsync(Guid commandId)
    {
        var command = await commands.GetAsync(commandId);
        command?.Complete();
        await db.SaveChangesAsync();
    }

    public async Task OnCommandFailedAsync(Guid commandId, string reason)
    {
        var command = await commands.GetAsync(commandId);
        command?.Fail(reason switch
        {
            "expired" => "Истёк срок действия команды",
            "no_response" => "Устройство не ответило",
            _ => "Устройство отклонило команду"
        });
        await db.SaveChangesAsync();
    }
}
