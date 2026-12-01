using PizzaTracker.Shared.Data;
using PizzaTracker.Shared.Events;
using PizzaTracker.Shared.Messaging;

namespace PizzaTracker.OrderApi.Consumers;

public class OrderDeliveredConsumer(IServiceScopeFactory scopeFactory, ILogger<OrderDeliveredConsumer> logger)
    : RabbitMqConsumerService(scopeFactory, logger)
{
    protected override string QueueName => QueueNames.OrderApiDelivered;

    protected override async Task HandleAsync(ReceivedMessage message, PizzaDbContext db, CancellationToken ct)
    {
        var delivered = message.Deserialize<OrderDelivered>();
        var order = await db.Orders.FindAsync([delivered.OrderId], ct)
            ?? throw new InvalidOperationException($"Ismeretlen rendelés: {delivered.OrderId}");

        order.Status = OrderStatus.Delivered;
        order.UpdatedAt = DateTime.UtcNow;
    }
}
