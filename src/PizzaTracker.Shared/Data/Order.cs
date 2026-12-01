namespace PizzaTracker.Shared.Data;

/// <summary>A rendelés – az OrderApi "tulajdona", csak ő írja.</summary>
public class Order
{
    public Guid Id { get; set; }
    public required string CustomerName { get; set; }
    public required string Pizza { get; set; }
    public OrderStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
