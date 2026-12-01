using PizzaTracker.Shared.Data;
using PizzaTracker.Shared.Messaging;

namespace PizzaTracker.Audit;

/// <summary>
/// "order.#" bindinggal MINDEN rendelés-eseményt megkap, és beírja az event_log táblába.
/// A többi szolgáltatás nem tud róla – utólag "rácsatlakoztatható" a rendszerre.
/// </summary>
public class AuditConsumer(IServiceScopeFactory scopeFactory, ILogger<AuditConsumer> logger)
    : RabbitMqConsumerService(scopeFactory, logger)
{
    protected override string QueueName => QueueNames.Audit;

    protected override Task HandleAsync(ReceivedMessage message, PizzaDbContext db, CancellationToken ct)
    {
        db.EventLog.Add(new EventLogEntry
        {
            MessageId = message.MessageId,
            RoutingKey = message.RoutingKey,
            Type = message.Type,
            Payload = message.Json,
            ReceivedAt = DateTime.UtcNow,
        });

        logger.LogInformation("📝 {RoutingKey,-16} {Json}", message.RoutingKey, message.Json);
        return Task.CompletedTask;
    }
}
