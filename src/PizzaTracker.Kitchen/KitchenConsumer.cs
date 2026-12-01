using PizzaTracker.Shared.Data;
using PizzaTracker.Shared.Events;
using PizzaTracker.Shared.Messaging;

namespace PizzaTracker.Kitchen;

/// <summary>
/// order.placed → megsüti a pizzát → order.baked
/// Indítsd el kétszer: a két "szakács" felváltva kapja a rendeléseket (competing consumers).
/// </summary>
public class KitchenConsumer(IServiceScopeFactory scopeFactory, ILogger<KitchenConsumer> logger)
    : RabbitMqConsumerService(scopeFactory, logger)
{
    private readonly string _chefName = $"Szakács-{Environment.ProcessId}";

    protected override string QueueName => QueueNames.Kitchen;

    protected override async Task HandleAsync(ReceivedMessage message, PizzaDbContext db, CancellationToken ct)
    {
        var order = message.Deserialize<OrderPlaced>();

        // Szándékos hiba a dead-letter queue bemutatásához 🍍
        if (order.Pizza.Contains("Hawaii", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Ananászos pizzát nem sütünk!");
        }

        logger.LogInformation("🔥 {Chef} süti: {Pizza} ({Customer})...", _chefName, order.Pizza, order.CustomerName);
        await Task.Delay(TimeSpan.FromSeconds(4), ct);

        var baked = new PizzaBaked(order.OrderId, order.CustomerName, order.Pizza, _chefName, DateTime.UtcNow);

        // Nem közvetlenül publikálunk: outboxba írjuk, ugyanabban a tranzakcióban,
        // amiben az inbox sor is bekerül. A közös OutboxPublisher küldi ki.
        db.OutboxMessages.Add(OutboxMessage.Create(RoutingKeys.PizzaBaked, baked));

        logger.LogInformation("✅ {Chef} kész: {Pizza}", _chefName, order.Pizza);
    }
}
