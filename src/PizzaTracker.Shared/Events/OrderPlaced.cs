namespace PizzaTracker.Shared.Events;

/// <summary>Leadtak egy rendelést. Kiadja: OrderApi. Routing key: order.placed</summary>
public record OrderPlaced(Guid OrderId, string CustomerName, string Pizza, DateTime PlacedAtUtc);
