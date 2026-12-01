using System.Text.Json;

namespace PizzaTracker.Shared.Messaging;

/// <summary>Egy beérkezett RabbitMQ üzenet, már "kicsomagolva".</summary>
public record ReceivedMessage(Guid MessageId, string Type, string RoutingKey, string Json)
{
    public T Deserialize<T>() =>
        JsonSerializer.Deserialize<T>(Json) ?? throw new InvalidOperationException($"Üres üzenet: {MessageId}");
}
