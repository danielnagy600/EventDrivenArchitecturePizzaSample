using RabbitMQ.Client;

namespace PizzaTracker.Shared.Messaging;

/// <summary>
/// A teljes "kábelezés" egy helyen. Minden szolgáltatás induláskor meghívja –
/// a declare műveletek idempotensek, így mindegy, ki indul el elsőként.
///
///   exchange "pizza.events" (topic)
///     binding "order.placed"    → queue "kitchen"             → Kitchen
///     binding "order.baked"     → queue "delivery"            → Delivery
///     binding "order.baked"     → queue "order-api.baked"     → OrderApi (státusz frissítés)
///     binding "order.delivered" → queue "order-api.delivered" → OrderApi (státusz frissítés)
///     binding "order.#"         → queue "audit"               → Audit (mindent naplóz)
///
///   exchange "pizza.dead-letter" (fanout) → queue "dead-letter"
///     ide kerül minden üzenet, amit egy consumer elutasít (nack, requeue: false)
/// </summary>
public static class RabbitMqTopology
{
    public static async Task DeclareAsync(IChannel channel, CancellationToken ct = default)
    {
        await channel.ExchangeDeclareAsync(ExchangeNames.Events, ExchangeType.Topic, durable: true, cancellationToken: ct);

        await channel.ExchangeDeclareAsync(ExchangeNames.DeadLetter, ExchangeType.Fanout, durable: true, cancellationToken: ct);
        await channel.QueueDeclareAsync(QueueNames.DeadLetter, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
        await channel.QueueBindAsync(QueueNames.DeadLetter, ExchangeNames.DeadLetter, routingKey: string.Empty, cancellationToken: ct);

        await DeclareQueueAsync(channel, QueueNames.Kitchen, RoutingKeys.OrderPlaced, ct);
        await DeclareQueueAsync(channel, QueueNames.Delivery, RoutingKeys.PizzaBaked, ct);
        await DeclareQueueAsync(channel, QueueNames.OrderApiBaked, RoutingKeys.PizzaBaked, ct);
        await DeclareQueueAsync(channel, QueueNames.OrderApiDelivered, RoutingKeys.OrderDelivered, ct);
        await DeclareQueueAsync(channel, QueueNames.Audit, RoutingKeys.AllOrderEvents, ct);
    }

    private static async Task DeclareQueueAsync(IChannel channel, string queue, string bindingKey, CancellationToken ct)
    {
        // A queue argumentuma mondja meg, hova kerüljön az elutasított üzenet.
        var arguments = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = ExchangeNames.DeadLetter,
        };

        await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false, arguments: arguments, cancellationToken: ct);
        await channel.QueueBindAsync(queue, ExchangeNames.Events, bindingKey, cancellationToken: ct);
    }
}
