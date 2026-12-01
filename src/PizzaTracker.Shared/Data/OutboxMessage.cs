using System.Text.Json;

namespace PizzaTracker.Shared.Data;

/// <summary>
/// OUTBOX PATTERN: az eseményt NEM közvetlenül küldjük a RabbitMQ-nak, hanem
/// ugyanabban a DB-tranzakcióban, mint az üzleti adatot, beírjuk ebbe a táblába.
/// Egy háttérfolyamat (<see cref="Messaging.OutboxPublisher"/>) küldi ki később.
///
/// Miért? Ha a mentés után, de a küldés előtt összeomlana a program, az esemény
/// elveszne (vagy fordítva: elküldenénk, de a mentés meghiúsulna).
/// Így vagy MINDKETTŐ megtörténik, vagy EGYIK SEM.
/// </summary>
public class OutboxMessage
{
    /// <summary>Ez lesz a RabbitMQ üzenet MessageId-ja is – erre épül az idempotencia.</summary>
    public Guid Id { get; set; }

    /// <summary>Melyik szolgáltatás írta (pl. "PizzaTracker.Kitchen") – mindenki csak a sajátját küldi ki.</summary>
    public required string Source { get; set; }
    public required string RoutingKey { get; set; }
    public required string Type { get; set; }
    public required string Payload { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? PublishedAt { get; set; }

    public static OutboxMessage Create(string routingKey, object @event) => new()
    {
        Id = Guid.NewGuid(),
        Source = Settings.ServiceName,
        RoutingKey = routingKey,
        Type = @event.GetType().Name,
        Payload = JsonSerializer.Serialize(@event),
        CreatedAt = DateTime.UtcNow,
    };
}
