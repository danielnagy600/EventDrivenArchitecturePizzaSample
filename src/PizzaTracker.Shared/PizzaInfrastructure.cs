using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PizzaTracker.Shared.Data;
using PizzaTracker.Shared.Messaging;

namespace PizzaTracker.Shared;

public static class PizzaInfrastructure
{
    /// <summary>
    /// Minden szolgáltatás közös beállításai: DB, outbox publisher, rövid egysoros log.
    /// IHostApplicationBuilder → működik a Web API-ban és a worker szolgáltatásokban is.
    /// </summary>
    public static void AddPizzaInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.Services.AddDbContext<PizzaDbContext>(options => options
            .UseNpgsql(Settings.PostgresConnectionString)
            .UseSnakeCaseNamingConvention());

        builder.Services.AddHostedService<OutboxPublisher>();

        builder.Logging.ClearProviders();
        builder.Logging.AddSimpleConsole(o =>
        {
            o.SingleLine = true;
            o.TimestampFormat = "HH:mm:ss ";
        });
        builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
        builder.Logging.AddFilter("Microsoft.Hosting.Lifetime", LogLevel.Information); // "Now listening on..."
        builder.Logging.AddFilter("System", LogLevel.Warning);
    }
}
