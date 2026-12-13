using System.Text.Json;
using DevicesService.Data;
using DevicesService.Models;
using DevicesService.Services;

namespace DevicesService.Api;

public static class Endpoints
{
    public static void MapDevicesApi(this WebApplication app)
    {
        app.MapGet("/health", () => new { status = "ok" });

        // Not routed by the API gateway, used by the device gateway on startup
        app.MapGet("/internal/devices", async (IDeviceRepository devices, CancellationToken ct) =>
            (await devices.ListAllAsync(ct)).Select(DeviceRegistry.Settings));

        var api = app.MapGroup("/api/v1");

        api.MapGet("/devices", async (Guid homeId, IDeviceRepository devices, CancellationToken ct) =>
            new ItemsResponse<DeviceSummaryResponse>((await devices.ListByHomeAsync(homeId, ct)).Select(DeviceSummaryResponse.From)));

        api.MapPost("/devices", async (CreateDeviceRequest request, DeviceRegistry registry, CancellationToken ct) =>
        {
            if (request.HomeId is not { } homeId || request.TypeId is not { } typeId || request.Name is null)
                throw ApiException.BadRequest("Нужно указать homeId, typeId и name");

            var (device, key) = await registry.RegisterAsync(
                new NewDevice(homeId, request.RoomId, typeId, request.Name, request.SerialNumber, request.Address), ct);
            return Results.Created($"/api/v1/devices/{device.Id}", new CreatedDeviceResponse(DeviceResponse.From(device), key));
        });

        api.MapGet("/devices/{deviceId}", async (Guid deviceId, IDeviceRepository devices, CancellationToken ct) =>
            DeviceResponse.From(await devices.GetAsync(deviceId, ct) ?? throw ApiException.DeviceNotFound()));

        api.MapPatch("/devices/{deviceId}", async (Guid deviceId, JsonElement body, DeviceRegistry registry, CancellationToken ct) =>
            DeviceResponse.From(await registry.UpdateAsync(deviceId, ParseChanges(body), ct)));

        api.MapDelete("/devices/{deviceId}", async (Guid deviceId, DeviceRegistry registry, CancellationToken ct) =>
        {
            await registry.RemoveAsync(deviceId, ct);
            return Results.NoContent();
        });

        api.MapGet("/device-types", async (IDeviceRepository devices, CancellationToken ct) =>
            new ItemsResponse<DeviceTypeResponse>((await devices.ListTypesAsync(ct)).Select(DeviceTypeResponse.From)));

        api.MapPost("/devices/{deviceId}/commands",
            async (Guid deviceId, CreateCommandRequest request, CommandHandler handler, CancellationToken ct) =>
            {
                if (request.RequestId is not { } requestId || request.Capability is null || request.Value is null)
                    throw ApiException.BadRequest("Нужно указать requestId, capability и value");

                // There is no authentication in the MVP, so the user who sent the command is unknown
                var command = await handler.HandleAsync(new CommandRequest(
                    requestId, deviceId, request.Capability, request.Value, CommandSource.User, InitiatorId: Guid.Empty), ct);
                return Results.Accepted($"/api/v1/commands/{command.Id}", CommandResponse.From(command));
            });

        api.MapGet("/commands/{commandId}", async (Guid commandId, ICommandRepository commands, CancellationToken ct) =>
            CommandResponse.From(await commands.GetAsync(commandId, ct) ?? throw ApiException.CommandNotFound()));
    }

    // A missing field is left as is, null clears it
    private static Action<Device> ParseChanges(JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object) throw ApiException.BadRequest("Ожидается объект с полями устройства");

        Action<Device>? changes = null;
        if (body.TryGetProperty("name", out var name))
        {
            var value = Text(name);
            changes += d => d.Name = value!;
        }
        if (body.TryGetProperty("roomId", out var roomId))
        {
            Guid? value = null;
            if (Text(roomId) is { } text)
                value = Guid.TryParse(text, out var id) ? id : throw ApiException.BadRequest("roomId должен быть в формате UUID");
            changes += d => d.RoomId = value;
        }
        if (body.TryGetProperty("address", out var address))
        {
            var value = Text(address);
            changes += d => d.Address = value;
        }
        return changes ?? throw ApiException.BadRequest("Нужно указать хотя бы одно поле: name, roomId или address");
    }

    private static string? Text(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null => null,
        JsonValueKind.String => value.GetString(),
        _ => throw ApiException.BadRequest("Одно из полей в неверном формате")
    };
}
