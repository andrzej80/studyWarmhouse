namespace DevicesService.Models;

/// <summary>A Kafka message saved in the same transaction as the data it describes.</summary>
public class OutboxMessage
{
    public Guid Id { get; init; }
    public required string Type { get; init; }
    public required string Key { get; init; }
    public required string Payload { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? SentAt { get; set; }
}
