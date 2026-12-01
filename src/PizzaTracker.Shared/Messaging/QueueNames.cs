namespace PizzaTracker.Shared.Messaging;

/// <summary>
/// Minden "érdeklődőnek" saját queue-ja van. Ha ugyanazt a queue-t több
/// példány olvassa (pl. két Kitchen), akkor SZÉTOSZTJÁK az üzeneteket
/// (competing consumers). Ha külön queue-juk van, MINDEGYIK megkapja.
/// </summary>
public static class QueueNames
{
    public const string Kitchen = "kitchen";
    public const string Delivery = "delivery";
    public const string OrderApiBaked = "order-api.baked";
    public const string OrderApiDelivered = "order-api.delivered";
    public const string Audit = "audit";

    public const string DeadLetter = "dead-letter";
}
