namespace PizzaTracker.Shared;

/// <summary>
/// Demóhoz egyszerűség kedvéért konstansok. Éles appban appsettings.json / környezeti változó.
/// A portok a docker-compose.yml-hez igazodnak (nem alapértelmezettek, hogy ne ütközzenek).
/// </summary>
public static class Settings
{
    public const string PostgresConnectionString =
        "Host=localhost;Port=5435;Database=pizza;Username=pizza;Password=pizza";

    public const string RabbitMqHost = "localhost";
    public const int RabbitMqPort = 5673;

    /// <summary>A futó program neve, pl. "PizzaTracker.Kitchen".</summary>
    public static string ServiceName { get; } =
        System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name ?? "unknown";
}
