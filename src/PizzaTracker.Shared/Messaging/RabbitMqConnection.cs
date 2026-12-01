using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace PizzaTracker.Shared.Messaging;

public static class RabbitMqConnection
{
    /// <summary>
    /// Kapcsolódik a brokerhez; ha még nem fut (pl. épp indul a konténer), újrapróbálja.
    /// Kapcsolat = drága TCP kapcsolat; rajta több könnyű "channel" nyitható.
    /// </summary>
    public static async Task<IConnection> CreateAsync(string clientName, ILogger logger, CancellationToken ct)
    {
        var factory = new ConnectionFactory
        {
            HostName = Settings.RabbitMqHost,
            Port = Settings.RabbitMqPort,
            ClientProvidedName = clientName, // a Management UI "Connections" fülén ez látszik
        };

        while (true)
        {
            try
            {
                return await factory.CreateConnectionAsync(ct);
            }
            catch (BrokerUnreachableException)
            {
                logger.LogWarning("RabbitMQ nem elérhető, újrapróbálás 3 mp múlva...");
                await Task.Delay(TimeSpan.FromSeconds(3), ct);
            }
        }
    }
}
