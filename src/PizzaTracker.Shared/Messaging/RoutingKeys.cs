namespace PizzaTracker.Shared.Messaging;

/// <summary>
/// Topic exchange routing kulcsok: pontokkal elválasztott szavak.
/// Binding mintában:  *  = pontosan egy szó,  #  = nulla vagy több szó.
/// Pl. "order.*" illeszkedik az "order.placed"-re, "order.#" mindenre, ami "order."-rel kezdődik.
/// </summary>
public static class RoutingKeys
{
    public const string OrderPlaced = "order.placed";
    public const string PizzaBaked = "order.baked";
    public const string OrderDelivered = "order.delivered";

    public const string AllOrderEvents = "order.#";
}
