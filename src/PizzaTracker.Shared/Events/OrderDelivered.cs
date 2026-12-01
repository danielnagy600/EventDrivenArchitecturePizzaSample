namespace PizzaTracker.Shared.Events;

/// <summary>Kiszállították a rendelést. Kiadja: Delivery. Routing key: order.delivered</summary>
public record OrderDelivered(Guid OrderId, string CustomerName, string DeliveredBy, DateTime DeliveredAtUtc);
