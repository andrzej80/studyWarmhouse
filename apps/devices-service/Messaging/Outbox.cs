using System.Text.Json;
using Confluent.Kafka;
using DevicesService.Data;
using DevicesService.Models;
using Microsoft.EntityFrameworkCore;

namespace DevicesService.Messaging;

public interface IOutbox
{
    void Add<T>(string type, Guid deviceId, T data);
}

public class Outbox(DevicesDbContext db) : IOutbox
{
    public void Add<T>(string type, Guid deviceId, T data)
    {
        var envelope = new Envelope<T>(Guid.NewGuid(), type, DateTime.UtcNow, data);
        db.Outbox.Add(new OutboxMessage
        {
            Id = envelope.MessageId,
            Type = type,
            Key = deviceId.ToString(),
            Payload = JsonSerializer.Serialize(envelope, MessageJson.Options),
            CreatedAt = envelope.OccurredAt
        });
    }
}

/// <summary>Sends saved messages to Kafka. After a failure the unsent messages are sent again.</summary>
public class OutboxPublisher(IServiceScopeFactory scopes, IProducer<string, string> producer, ILogger<OutboxPublisher> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(500);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                await PublishAsync(ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                logger.LogError(e, "Failed to publish outbox messages");
            }
        }
    }

    private async Task PublishAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<DevicesDbContext>();

        var messages = await db.Outbox.Where(m => m.SentAt == null).OrderBy(m => m.CreatedAt).Take(100).ToListAsync(ct);
        foreach (var message in messages)
        {
            await producer.ProduceAsync(Topics.ForMessage(message.Type),
                new Message<string, string> { Key = message.Key, Value = message.Payload }, ct);
            message.SentAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Published {Type} for device {DeviceId}", message.Type, message.Key);
        }
    }
}
