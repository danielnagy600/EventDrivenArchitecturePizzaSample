namespace PizzaTracker.Shared.Events;

/// <summary>Elkészült a pizza. Kiadja: Kitchen. Routing key: order.baked</summary>
public record PizzaBaked(Guid OrderId, string CustomerName, string Pizza, string BakedBy, DateTime BakedAtUtc);
