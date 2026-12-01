namespace PizzaTracker.Shared.Data;

/// <summary>Az Audit szolgáltatás naplója: minden esemény, ami a rendszeren átment.</summary>
public class EventLogEntry
{
    public long Id { get; set; }
    public Guid MessageId { get; set; }
    public required string RoutingKey { get; set; }
    public required string Type { get; set; }
    public required string Payload { get; set; }
    public DateTime ReceivedAt { get; set; }
}
