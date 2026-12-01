using PizzaTracker.Shared.Data;
using PizzaTracker.Shared.Events;
using PizzaTracker.Shared.Messaging;

namespace PizzaTracker.OrderApi.Consumers;

/// <summary>
/// Az OrderApi is feliratkozik az order.baked eseményre, hogy frissítse a saját
/// orders tábláját. A Kitchen nem írja közvetlenül az orders táblát – csak eseményt küld.
/// </summary>
public class OrderBakedConsumer(IServiceScopeFactory scopeFactory, ILogger<OrderBakedConsumer> logger)
    : RabbitMqConsumerService(scopeFactory, logger)
{
    protected override string QueueName => QueueNames.OrderApiBaked;

    protected override async Task HandleAsync(ReceivedMessage message, PizzaDbContext db, CancellationToken ct)
    {
        var baked = message.Deserialize<PizzaBaked>();
        var order = await db.Orders.FindAsync([baked.OrderId], ct)
            ?? throw new InvalidOperationException($"Ismeretlen rendelés: {baked.OrderId}");

        order.Status = OrderStatus.Baked;
        order.UpdatedAt = DateTime.UtcNow;
    }
}
