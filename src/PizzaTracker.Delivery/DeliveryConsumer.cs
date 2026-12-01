using PizzaTracker.Shared.Data;
using PizzaTracker.Shared.Events;
using PizzaTracker.Shared.Messaging;

namespace PizzaTracker.Delivery;

/// <summary>order.baked → kiviszi → order.delivered</summary>
public class DeliveryConsumer(IServiceScopeFactory scopeFactory, ILogger<DeliveryConsumer> logger)
    : RabbitMqConsumerService(scopeFactory, logger)
{
    private static readonly string[] Couriers = ["Robi 🛵", "Kata 🚲", "Laci 🚗"];

    protected override string QueueName => QueueNames.Delivery;

    protected override async Task HandleAsync(ReceivedMessage message, PizzaDbContext db, CancellationToken ct)
    {
        var baked = message.Deserialize<PizzaBaked>();
        var courier = Couriers[Random.Shared.Next(Couriers.Length)];

        logger.LogInformation("🚀 {Courier} viszi: {Pizza} → {Customer}", courier, baked.Pizza, baked.CustomerName);
        await Task.Delay(TimeSpan.FromSeconds(3), ct);

        var delivered = new OrderDelivered(baked.OrderId, baked.CustomerName, courier, DateTime.UtcNow);
        db.OutboxMessages.Add(OutboxMessage.Create(RoutingKeys.OrderDelivered, delivered));

        logger.LogInformation("📦 Kiszállítva: {Customer}", baked.CustomerName);
    }
}
