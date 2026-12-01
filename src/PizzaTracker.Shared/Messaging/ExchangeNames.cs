namespace PizzaTracker.Shared.Messaging;

public static class ExchangeNames
{
    /// <summary>Topic exchange – minden esemény ide megy, routing key alapján osztja szét.</summary>
    public const string Events = "pizza.events";

    /// <summary>Dead letter exchange – ide kerülnek a feldolgozhatatlan üzenetek.</summary>
    public const string DeadLetter = "pizza.dead-letter";
}
