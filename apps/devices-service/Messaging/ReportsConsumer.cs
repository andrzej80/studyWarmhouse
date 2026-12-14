using System.Text.Json;
using Confluent.Kafka;
using DevicesService.Services;

namespace DevicesService.Messaging;

/// <summary>Reads device states and command results published by the device gateway.</summary>
public class ReportsConsumer(IServiceScopeFactory scopes, IConsumer<string, string> consumer, ILogger<ReportsConsumer> logger)
    : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken ct) => Task.Run(() => ConsumeAsync(ct), ct);

    private async Task ConsumeAsync(CancellationToken ct)
    {
        consumer.Subscribe(Topics.DeviceReports);
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var result = consumer.Consume(ct);
                await HandleWithRetryAsync(result.Message.Value, ct);
                consumer.Commit(result);
            }
            catch (KafkaException e)
            {
                logger.LogWarning("Kafka error: {Reason}", e.Error.Reason);
                await Task.Delay(TimeSpan.FromSeconds(1), ct);
            }
        }
    }

    private async Task HandleWithRetryAsync(string json, CancellationToken ct)
    {
        while (true)
        {
            try
            {
                await HandleAsync(json);
                return;
            }
            catch (JsonException e)
            {
                logger.LogError(e, "Skipped an invalid message: {Message}", json);
                return;
            }
            catch (Exception e)
            {
                logger.LogError(e, "Failed to handle a message, retrying");
                await Task.Delay(TimeSpan.FromSeconds(2), ct);
            }
        }
    }

    private async Task HandleAsync(string json)
    {
        await using var scope = scopes.CreateAsyncScope();
        var states = scope.ServiceProvider.GetRequiredService<StateManager>();

        switch (Parse<JsonElement>(json).Type)
        {
            case MessageTypes.StateReported:
                var reported = Parse<StateReported>(json);
                await states.OnStateReportedAsync(reported.Data, reported.OccurredAt);
                break;
            case MessageTypes.CommandCompleted:
                await states.OnCommandCompletedAsync(Parse<CommandCompleted>(json).Data.CommandId);
                break;
            case MessageTypes.CommandFailed:
                var failed = Parse<CommandFailed>(json).Data;
                await states.OnCommandFailedAsync(failed.CommandId, failed.Reason);
                break;
        }
    }

    private static Envelope<T> Parse<T>(string json)
    {
        var envelope = JsonSerializer.Deserialize<Envelope<T>>(json, MessageJson.Options);
        return envelope is null || envelope.Data is null ? throw new JsonException("The message has no data") : envelope;
    }
}
